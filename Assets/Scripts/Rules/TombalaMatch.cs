using System;
using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>
    /// Bir elin hakemi. Sadece host'ta çalışır: sayıları çeker, komutları doğrular, kartları ve olayları uygular.
    /// Unity'ye bağlı değildir. Dışarıdan üç şey yapılır:
    ///   Tick(süre)              -> zamanı ilerletir
    ///   Handle(oyuncu, komut)   -> bir oyuncunun yapmak istediği şeyi dener, kurala uymuyorsa yok sayar
    ///   CreateSnapshot(oyuncu)  -> o oyuncunun görebileceği durumu verir
    /// </summary>
    public sealed partial class TombalaMatch
    {
        static readonly int[] ScoreByClaim = { 0, 1, 2, 4 }; // ClaimType sırasıyla: yok, 1. çinko, 2. çinko, tombala

        readonly MatchSettings settings;
        readonly Random random;
        readonly List<MatchPlayer> players = new List<MatchPlayer>();

        /// <summary>Bohçadaki, birinin kartında hâlâ açık duran sayılar. Bir sayıyı isteyen herkes kapattıysa o taş bir daha çıkmaz.</summary>
        readonly List<int> numberBag = new List<int>();

        /// <summary>Bohçadaki boş taşlar: kimsenin kartında olmayan sayılar.</summary>
        readonly List<int> blankBag = new List<int>();

        /// <summary>El Çabukluğu'yla seçilmiş, sırasını bekleyen sayılar.</summary>
        readonly Queue<int> plannedNumbers = new Queue<int>();

        MatchPhase phase;
        float secondsToNextStep;
        float secondsOfStep;
        bool isWaitingForTombala;
        int handfulCount;
        int drawCount;

        /// <summary>Bu avuçtan okunmuş, masada açık duran taşlar. En yenisi sonda.</summary>
        readonly List<int> openStones = new List<int>();

        /// <summary>Açık taşların bilmeceleri, aynı sırayla. Taşı dayı çekmediyse boş yazıdır.</summary>
        readonly List<string> riddles = new List<string>();
        bool areRiddlesSolved;

        /// <summary>Avuçta olup daha okunmamış taşlar.</summary>
        readonly Queue<int> unreadStones = new Queue<int>();
        float secondsToNextReading;
        float secondsBetweenReadings;
        float secondsSinceLastReading;

        string firstCinkoPlayerId = "";
        string secondCinkoPlayerId = "";
        string winnerPlayerId = "";

        /// <summary>Bir şey oldu. İkinci değer: olayı görecek tek oyuncunun kimliği, herkes görecekse null.</summary>
        public event Action<MatchEvent, string> EventRaised;

        /// <param name="readClock">Yılbaşı geri sayımı için bilgisayarın saati. Denemelerde sahte saat verilebilir.</param>
        public TombalaMatch(MatchSettings settings, IReadOnlyList<(string playerId, string displayName)> participants, Random random, Func<DateTime> readClock = null)
        {
            this.readClock = readClock ?? (() => DateTime.Now);
            this.settings = settings;
            this.random = random;
            foreach ((string playerId, string displayName) in participants)
                players.Add(new MatchPlayer(playerId, displayName));
        }

        public MatchPhase Phase => phase;
        public HouseEventType ActiveEvent => activeEvent;
        public IReadOnlyList<MatchPlayer> Players => players;
        public IReadOnlyList<int> OpenStones => openStones;
        public int BagCount => numberBag.Count;
        public int DrawCount => drawCount;
        public int HandfulCount => handfulCount;

        /// <summary>Dinleyiciler EventRaised'e bağlandıktan sonra bir kez çağrılır.</summary>
        public void Start()
        {
            if (settings.houseEventsEnabled)
                foreach (MatchPlayer player in players) DealCard(player); // herkes ele bir kartla başlar
            LayTicketsOnTable();
        }

        public MatchPlayer FindPlayer(string playerId) => players.Find(player => player.PlayerId == playerId);

        // ---------------------------------------------------------------- Zaman

        public void Tick(float deltaSeconds)
        {
            if (phase == MatchPhase.Finished) return;
            if (phase == MatchPhase.PickingTickets) { TickPicking(deltaSeconds); return; }

            foreach (MatchPlayer player in players)
            {
                player.LockSecondsLeft = Math.Max(0f, player.LockSecondsLeft - deltaSeconds);
                if (phase == MatchPhase.Drawing) TickDrawChoice(player, deltaSeconds);
                TickFallenStone(player, deltaSeconds);
            }

            secondsSinceEventStart += deltaSeconds;
            if (TryStartMidnightCountdown()) return;

            secondsToNextStep -= deltaSeconds;
            if (openStones.Count > 0)
            {
                TickReading(deltaSeconds);
                if (secondsToNextStep <= 0f) ClearHandful();
                return;
            }
            if (secondsToNextStep > 0f) return;

            if (IsActiveEventOver) EndHouseEvent();
            DiscardUnneededNumbers();
            if (numberBag.Count == 0) WaitForTombalaOrFinish();
            else if (announcedEvent != HouseEventType.None) StartHouseEvent(announcedEvent);
            else DrawHandful();
        }

        void TickDrawChoice(MatchPlayer player, float deltaSeconds)
        {
            if (player.DrawChoices.Count == 0) return;
            player.DrawChoiceSecondsLeft -= deltaSeconds;
            if (player.DrawChoiceSecondsLeft <= 0f) player.DrawChoices.Clear(); // süre doldu: hakkı yandı
        }

        void StartStep(float seconds)
        {
            secondsOfStep = seconds;
            secondsToNextStep = seconds;
        }

        void StartDrawing(float secondsToFirstDraw)
        {
            phase = MatchPhase.Drawing;
            StartStep(secondsToFirstDraw);
        }

        // ---------------------------------------------------------------- Taş çekme

        bool IsBlank(int number) => !players.Exists(player => player.Ticket.Contains(number));
        bool IsNeededBySomeone(int number) => players.Exists(player => player.Needs(number));

        /// <summary>Joker'le kapatılmış olabilir: kimsenin beklemediği sayı bohçada durmasın.</summary>
        void DiscardUnneededNumbers() => numberBag.RemoveAll(number => !IsNeededBySomeone(number));

        /// <summary>El bohçadan bir avuç taşla çıkar. İlk taş hemen okunur, gerisi sırayla.</summary>
        void DrawHandful()
        {
            handfulCount++;
            for (int count = 0; count < MatchSettings.StonesPerHandful && numberBag.Count > 0; count++) unreadStones.Enqueue(TakeNextNumber());

            int stoneCount = unreadStones.Count;
            float secondsOfFullHandful = settings.secondsPerHandful * (activeEvent == HouseEventType.Greeting ? settings.greetingDurationShare : 1f);
            secondsBetweenReadings = secondsOfFullHandful / (MatchSettings.StonesPerHandful + 1);
            StartStep(secondsBetweenReadings * (stoneCount + 1));
            areRiddlesSolved = false;
            Raise(new MatchEvent { type = MatchEventType.HandfulDrawn, number = stoneCount });
            AnnounceEventOfNextHandful();
            ReadNextStone();
        }

        void TickReading(float deltaSeconds)
        {
            secondsSinceLastReading += deltaSeconds;
            if (unreadStones.Count == 0)
            {
                if (secondsSinceLastReading >= secondsBetweenReadings) areRiddlesSolved = true; // son bir ara boyunca açık kalır
                return;
            }
            secondsToNextReading -= deltaSeconds;
            if (secondsToNextReading <= 0f) ReadNextStone();
        }

        void ReadNextStone()
        {
            int number = unreadStones.Dequeue();
            if (!IsBlank(number) && !IsNeededBySomeone(number))
            {   // okunmayı beklerken Joker'le kapatılmış
                if (unreadStones.Count > 0) ReadNextStone();
                return;
            }
            bool isRiddle = activeEvent == HouseEventType.UncleDraws;
            openStones.Add(number);
            riddles.Add(isRiddle ? UncleRiddles.Create(number, random) : "");
            drawCount++;
            secondsToNextReading = secondsBetweenReadings;
            secondsSinceLastReading = 0f;
            foreach (MatchPlayer player in players)
            {
                if (player.ImmuneDrawsLeft > 0) player.ImmuneDrawsLeft--;
            }
            Raise(new MatchEvent { type = MatchEventType.NumberDrawn, number = isRiddle ? 0 : number });
        }

        /// <summary>
        /// Süre doldu. Taşı alanın taşı kartında kalır. Alamayan varsa onun için aynı sayı bohçaya geri konur, sonra yeniden çıkar.
        /// </summary>
        void ClearHandful()
        {
            foreach (MatchPlayer player in players)
                foreach (int number in openStones)
                    if (player.CanTake(number)) Raise(new MatchEvent { type = MatchEventType.StoneMissed, number = number }, player.PlayerId);
            if (activeEvent != HouseEventType.None) eventHandfulsLeft--;
            EmptyTheTable();
            StartStep(settings.secondsBetweenHandfuls);
        }

        /// <summary>Masadaki ve avuçtaki taşlardan hâlâ istenenler bohçaya döner.</summary>
        void EmptyTheTable()
        {
            var stones = new List<int>(openStones);
            stones.AddRange(unreadStones);
            openStones.Clear();
            unreadStones.Clear();
            riddles.Clear();
            foreach (MatchPlayer player in players)
            {
                player.IsFogged = false; // sis tek avuçluktur
                player.LostOpenNumbers.Clear();
            }
            List<int> returnedStones = stones.FindAll(IsNeededBySomeone);
            foreach (int number in returnedStones) PutBackInBag(number);
            Raise(new MatchEvent { type = MatchEventType.HandfulCleared, number = returnedStones.Count });
        }

        int TakeNextNumber()
        {
            while (plannedNumbers.Count > 0)
            {
                int plannedNumber = plannedNumbers.Dequeue();
                if (numberBag.Remove(plannedNumber)) return plannedNumber; // bu arada başka yoldan çekildiyse atla
            }
            bool isBlank = blankBag.Count > 0 && random.NextDouble() < settings.blankStoneChance;
            return TombalaTicket.TakeRandom(isBlank ? blankBag : numberBag, random);
        }

        /// <summary>Bohça boşsa birinin kartı dolmuş demektir: tombala demesi için biraz beklenir.</summary>
        void WaitForTombalaOrFinish()
        {
            if (isWaitingForTombala) { FinishMatch(""); return; }
            isWaitingForTombala = true;
            StartStep(settings.secondsAfterLastDraw);
        }

        // ---------------------------------------------------------------- Komutlar

        public void Handle(string playerId, PlayerCommand command)
        {
            MatchPlayer player = FindPlayer(playerId);
            if (player == null || command == null || phase == MatchPhase.Finished) return;
            if (phase == MatchPhase.PickingTickets)
            {
                if (command.type == CommandType.PickTicket) PickTicket(player, command.number);
                return;
            }

            if (command.type == CommandType.FinishEventTask) { FinishEventTask(player, command.number == 1); return; }
            if (command.type == CommandType.GreetPlayer) { Greet(player, command.targetPlayerId); return; }
            if (player.IsLocked) return;
            if (command.type == CommandType.MarkNumber) { MarkNumber(player, command.number); return; }
            if (phase != MatchPhase.Drawing) return; // duraklamada sadece taş konur

            switch (command.type)
            {
                case CommandType.ClaimCinko: ClaimCinko(player); break;
                case CommandType.ClaimTombala: ClaimTombala(player); break;
                case CommandType.PlayCard: PlayCard(player, command); break;
                case CommandType.ChooseDrawNumber: ChooseDrawNumber(player, command.number); break;
            }
        }

        void MarkNumber(MatchPlayer player, int number)
        {
            if (IsTicketCovered(player)) return; // önce kediyi okşasın, çayı kaldırsın
            bool isOpen = openStones.Contains(number);
            bool isOnTicket = player.Ticket.Contains(number);
            if (player.MarkedNumbers.Contains(number) || !isOnTicket && !isOpen) return;
            if (isOpen && player.LostOpenNumbers.Contains(number)) return; // yeniden çekilmesini beklesin
            if (isOnTicket && isOpen || player.ScatteredNumbers.Contains(number))
            {
                player.MarkedNumbers.Add(number);
                player.ScatteredNumbers.Remove(number);
                UpdateEventRaceAfterMark(player);
                return;
            }

            player.HasEventMistake = true;
            Raise(new MatchEvent { type = MatchEventType.WrongMark, playerId = player.PlayerId, number = number }, player.PlayerId);
            // ceza olmasa bütün sayılara (ya da masadaki bütün taşlara) basıp geçmek bedava olurdu
            player.LockSecondsLeft = player.ScatteredNumbers.Count > 0 ? settings.wrongReturnLockSeconds : settings.MistakeLockSeconds;
        }

        /// <summary>Oyuncunun kapattığı taşlardan biri bohçaya döner. Aynı sayıyı kapatmış diğer oyuncular etkilenmez.</summary>
        void LoseRandomStone(MatchPlayer player, string causedByPlayerId)
        {
            var closedNumbers = new List<int>(player.MarkedNumbers);
            closedNumbers.AddRange(player.ScatteredNumbers);
            if (closedNumbers.Count == 0) return;

            int lostNumber = closedNumbers[random.Next(closedNumbers.Count)];
            player.MarkedNumbers.Remove(lostNumber);
            player.ScatteredNumbers.Remove(lostNumber);
            SendBackToBag(player, lostNumber);
            Raise(new MatchEvent { type = MatchEventType.StoneLost, playerId = causedByPlayerId, targetPlayerId = player.PlayerId, number = lostNumber }, player.PlayerId);
        }

        /// <summary>Oyuncunun kaybettiği taş. Hâlâ masada açıksa hemen geri alınamaz, avuç kalkınca bohçaya girer.</summary>
        void SendBackToBag(MatchPlayer player, int number)
        {
            if (openStones.Contains(number)) player.LostOpenNumbers.Add(number);
            PutBackInBag(number);
        }

        void PutBackInBag(int number)
        {
            bool isAlreadyInPlay = numberBag.Contains(number) || openStones.Contains(number) || unreadStones.Contains(number);
            if (!isAlreadyInPlay) numberBag.Add(number);
            if (!isWaitingForTombala) return;
            isWaitingForTombala = false; // bohçada yine taş var, çekiliş sürer
            StartStep(settings.secondsBetweenHandfuls);
        }

        void ClaimCinko(MatchPlayer player)
        {
            int completedRows = player.CompletedRowCount;
            if (completedRows == 0) { RejectClaim(player, ClaimType.FirstCinko); return; }

            if (firstCinkoPlayerId == "")
            {
                firstCinkoPlayerId = player.PlayerId;
                AcceptClaim(player, ClaimType.FirstCinko);
            }
            else if (secondCinkoPlayerId == "" && completedRows >= 2)
            {
                secondCinkoPlayerId = player.PlayerId;
                AcceptClaim(player, ClaimType.SecondCinko);
            }
            else
            {   // satırı gerçekten dolu ama çinko kapılmış: ceza yok
                Raise(new MatchEvent { type = MatchEventType.ClaimLate, playerId = player.PlayerId }, player.PlayerId);
            }
        }

        void ClaimTombala(MatchPlayer player)
        {
            if (!player.HasFullTicket) { RejectClaim(player, ClaimType.Tombala); return; }
            AcceptClaim(player, ClaimType.Tombala);
            FinishMatch(player.PlayerId);
        }

        void AcceptClaim(MatchPlayer player, ClaimType claim)
        {
            player.RoundScore += ScoreByClaim[(int)claim];
            Raise(new MatchEvent { type = MatchEventType.ClaimAccepted, playerId = player.PlayerId, claim = claim });
        }

        void RejectClaim(MatchPlayer player, ClaimType claim)
        {
            player.LockSecondsLeft = settings.MistakeLockSeconds;
            Raise(new MatchEvent { type = MatchEventType.ClaimFalse, playerId = player.PlayerId, claim = claim });
        }

        void FinishMatch(string winnerId)
        {
            phase = MatchPhase.Finished;
            winnerPlayerId = winnerId;
            secondsToNextStep = 0f;
            Raise(new MatchEvent { type = MatchEventType.MatchFinished, playerId = winnerId });
        }

        // ---------------------------------------------------------------- Özel kartlar

        void PlayCard(MatchPlayer player, PlayerCommand command)
        {
            if (command.cardIndex < 0 || command.cardIndex >= player.Hand.Count) return;
            PowerCardType card = player.Hand[command.cardIndex];
            MatchPlayer target = PowerCards.NeedsTarget(card) ? FindPlayer(command.targetPlayerId) : null;
            if (!CanPlayCard(player, card, target, command.number)) return;

            player.Hand.RemoveAt(command.cardIndex);
            Raise(new MatchEvent { type = MatchEventType.CardPlayed, playerId = player.PlayerId, card = card, targetPlayerId = target?.PlayerId ?? "" });

            if (target != null)
            {
                target.ImmuneDrawsLeft = settings.attackImmunityDraws;
                if (target.HasShield)
                {
                    target.HasShield = false;
                    Raise(new MatchEvent { type = MatchEventType.AttackBlocked, playerId = player.PlayerId, card = card, targetPlayerId = target.PlayerId });
                    return;
                }
            }

            switch (card)
            {
                case PowerCardType.Eraser: LoseRandomStone(target, player.PlayerId); break;
                case PowerCardType.Fog: target.IsFogged = true; break;
                case PowerCardType.Shield: player.HasShield = true; break;
                case PowerCardType.SleightOfHand: OfferDrawChoices(player); break;
                case PowerCardType.Joker:
                    player.MarkedNumbers.Add(command.number);
                    break;
            }
        }

        /// <summary>Kart şu an oynanabilir mi? Oynanamayan kart elde kalır, boşa gitmez.</summary>
        public bool CanPlayCard(MatchPlayer player, PowerCardType card, MatchPlayer target, int number)
        {
            switch (card)
            {
                case PowerCardType.Eraser: return CanAttack(player, target) && target.MarkedNumbers.Count > 0;
                case PowerCardType.Fog: return CanAttack(player, target);
                case PowerCardType.Shield: return !player.HasShield;
                case PowerCardType.SleightOfHand: return numberBag.FindAll(IsNeededBySomeone).Count > 1 && player.DrawChoices.Count == 0;
                case PowerCardType.Joker: // son sayı Joker'le kapatılamaz
                    return player.Ticket.Contains(number) && !player.MarkedNumbers.Contains(number)
                        && player.MarkedNumbers.Count < TombalaTicket.NumberCount - 1;
                default: return false;
            }
        }

        static bool CanAttack(MatchPlayer attacker, MatchPlayer target) => target != null && target != attacker && target.ImmuneDrawsLeft == 0;

        void OfferDrawChoices(MatchPlayer player)
        {
            DiscardUnneededNumbers();
            var candidates = new List<int>(numberBag);
            player.DrawChoices.Add(TombalaTicket.TakeRandom(candidates, random));
            player.DrawChoices.Add(TombalaTicket.TakeRandom(candidates, random));
            player.DrawChoiceSecondsLeft = settings.sleightOfHandSeconds;
        }

        void ChooseDrawNumber(MatchPlayer player, int number)
        {
            if (!player.DrawChoices.Contains(number)) return;
            player.DrawChoices.Clear();
            plannedNumbers.Enqueue(number);
        }

        // ---------------------------------------------------------------- Dışarıya bilgi

        void Raise(MatchEvent matchEvent, string onlyForPlayerId = null) => EventRaised?.Invoke(matchEvent, onlyForPlayerId);

        /// <summary>Bilmecesi sorulan taşların sayısı 0 görünür; son bilmeceden biraz sonra hepsi birden açılır.</summary>
        int[] VisibleStones()
        {
            int[] stones = openStones.ToArray();
            for (int index = 0; index < stones.Length; index++)
                if (IsHiddenByRiddle(index)) stones[index] = 0;
            return stones;
        }

        bool IsHiddenByRiddle(int openStoneIndex) => riddles[openStoneIndex] != "" && !areRiddlesSolved;

        static int MarkedCellBits(MatchPlayer player)
        {
            int bits = 0;
            for (int cell = 0; cell < TombalaTicket.CellCount; cell++)
                if (player.MarkedNumbers.Contains(player.Ticket.Cells[cell])) bits |= 1 << cell;
            return bits;
        }

        public MatchSnapshot CreateSnapshot(string playerId)
        {
            MatchPlayer localPlayer = FindPlayer(playerId);
            if (localPlayer == null) throw new ArgumentException("Bu elde böyle bir oyuncu yok: " + playerId);
            var snapshot = new MatchSnapshot
            {
                phase = phase,
                houseEventsEnabled = settings.houseEventsEnabled,
                openStones = VisibleStones(),
                riddles = riddles.ToArray(),
                areAllStonesOpen = openStones.Count > 0 && unreadStones.Count == 0,
                announcedEvent = announcedEvent,
                activeEvent = activeEvent,
                isLocalEventTaskDone = localPlayer.IsEventTaskDone,
                scatteredStoneCount = localPlayer.ScatteredNumbers.Count,
                fallenSeconds = Math.Max(0f, localPlayer.FallenSecondsLeft),
                tableTickets = phase == MatchPhase.PickingTickets ? tableTickets.ToArray() : new TableTicket[0],
                isScoreDoubled = localPlayer.RoundScoreMultiplier > 1,
                remainingNumberCount = numberBag.Count,
                secondsToNextStep = Math.Max(0f, secondsToNextStep),
                secondsOfStep = secondsOfStep,
                firstCinkoPlayerId = firstCinkoPlayerId,
                secondCinkoPlayerId = secondCinkoPlayerId,
                winnerPlayerId = winnerPlayerId,
                localPlayerId = playerId,
                ticketCells = (int[])localPlayer.Ticket.Cells.Clone(),
                markedCells = Array.ConvertAll(localPlayer.Ticket.Cells, number => number != 0 && localPlayer.MarkedNumbers.Contains(number)),
                hand = localPlayer.Hand.ToArray(),
                drawChoices = localPlayer.DrawChoices.ToArray(),
                lockSeconds = localPlayer.LockSecondsLeft,
                lostOpenNumbers = new List<int>(localPlayer.LostOpenNumbers).ToArray(),
                players = new PlayerSummary[players.Count]
            };
            for (int index = 0; index < players.Count; index++)
            {
                MatchPlayer player = players[index];
                snapshot.players[index] = new PlayerSummary
                {
                    playerId = player.PlayerId,
                    displayName = player.DisplayName,
                    markedCount = player.MarkedNumbers.Count,
                    handCount = player.Hand.Count,
                    score = player.Score,
                    roundScore = player.RoundScore * player.RoundScoreMultiplier,
                    hasShield = player.HasShield,
                    isFogged = player.IsFogged,
                    immuneDrawsLeft = player.ImmuneDrawsLeft,
                    isGreeted = localPlayer.GreetedPlayerIds.Contains(player.PlayerId),
                    ticketColor = player.Ticket.ColorIndex,
                    ticketCells = player.Ticket.Cells,
                    markedCellBits = MarkedCellBits(player)
                };
            }
            return snapshot;
        }
    }
}
