using System;
using System.Collections.Generic;
using Tombala.Audio;
using Tombala.Rules;
using Tombala.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>
    /// Oyun ekranı. Kural bilmez: oturumdan gelen son durumu (MatchSnapshot) gösterir, tıklamaları komut olarak yollar.
    /// Kendi bildiği tek şey, oyuncunun o an hangi kartı oynamak üzere seçtiğidir.
    /// </summary>
    public sealed class MatchView
    {
        /// <summary>Oyuncu masadan kalkmak istedi.</summary>
        public event Action LeaveRequested;

        const int NoSelection = -1;
        const float OthersVolume = 0.45f; // başkasının sesi seninkinden kısık
        const int HandSize = 2, DrawChoiceCount = 2;
        const long BagStirMilliseconds = 160, RummageDelayMilliseconds = 700, DealDelayMilliseconds = 30, DealSoundSpacingMilliseconds = 130, StartingCardsDelayMilliseconds = 1200;
        const float FuseVolume = 0.3f;

        readonly VisualElement root, lockTag, fallenTag, eventNote, bag, drawChoiceOverlay, midnightOverlay, confetti;
        readonly Label clockLabel, roundLabel, scoreLabel, lockLabel, fallenLabel, cardTipLabel, eventNoteLabel, midnightNumber;
        readonly Button[] drawChoiceButtons = new Button[DrawChoiceCount];
        readonly PowerCardView[] handCards = new PowerCardView[HandSize];
        readonly List<VisualElement> scatteredStones;
        readonly VisualElement playAgainButton, backToLobbyButton, cinkoButton;
        readonly TicketView ticket;
        readonly DrawnStonesView drawnStones;
        readonly FuseView fuse;
        readonly StatusIconsView selfIcons;
        readonly RulesView rules;
        readonly TicketTableView ticketTable;
        readonly RivalPreviewView preview;
        readonly GameSettingsView settings;
        readonly RivalListView rivals;
        readonly BannerView banner;
        readonly ResultView result;
        readonly CatView cat;
        readonly TeaView tea;
        readonly DarknessView darkness;
        readonly GameSounds sounds;

        IRoomSession session;
        HostRoom hostRoom;
        MatchSnapshot snapshot;
        HouseEventType shownEvent;
        bool areTicketsDealt;
        int selectedCardIndex = NoSelection, hoveredCardIndex = NoSelection;

        public MatchView(VisualElement root, VisualElement stage, GameSounds sounds)
        {
            this.root = root;
            this.sounds = sounds;
            lockTag = root.Q("LockTag");
            lockLabel = root.Q<Label>("LockLabel");
            fallenTag = root.Q("FallenTag");
            fallenLabel = root.Q<Label>("FallenLabel");
            cardTipLabel = root.Q<Label>("CardTipLabel");
            eventNote = root.Q("EventNote");
            eventNoteLabel = root.Q<Label>("EventNoteLabel");
            bag = root.Q("Bag");
            roundLabel = root.Q<Label>("RoundLabel");
            clockLabel = root.Q<Label>("ClockLabel");
            scoreLabel = root.Q<Label>("ScoreLabel");
            drawChoiceOverlay = root.Q("DrawChoiceOverlay");
            midnightOverlay = root.Q("MidnightOverlay");
            midnightNumber = root.Q<Label>("MidnightNumber");
            confetti = root.Q("Confetti");
            scatteredStones = root.Query<VisualElement>(className: "scattered").ToList();

            ticket = new TicketView(root.Q("Ticket"));
            ticket.NumberClicked += OnNumberClicked;
            drawnStones = new DrawnStonesView(root);
            drawnStones.StoneClicked += OnNumberClicked;
            fuse = new FuseView(root.Q("Fuse"));
            selfIcons = new StatusIconsView(root.Q("SelfStatus"));
            rules = new RulesView(root.Q("Rules"), sounds);
            rules.Confirmed += () => Send(new PlayerCommand { type = CommandType.ReadyToPlay });
            ticketTable = new TicketTableView(root.Q("TicketTable"), sounds);
            ticketTable.TicketPicked += ticketIndex => Send(new PlayerCommand { type = CommandType.PickTicket, number = ticketIndex });
            preview = new RivalPreviewView(root.Q("PreviewOverlay"));
            preview.Closed += ClosePreview;
            settings = new GameSettingsView(root.Q("SettingsOverlay"), root.Q<Button>("SettingsButton"), sounds);
            settings.LeaveRequested += () => LeaveRequested?.Invoke();
            rivals = new RivalListView(root.Q("Rivals"));
            rivals.RivalClicked += OnRivalClicked;
            banner = new BannerView(root.Q("Banner"));
            result = new ResultView(root.Q("ResultOverlay"));
            darkness = new DarknessView(root.Q("Darkness"), stage);
            cat = new CatView(root.Q("Cat"), sounds);
            cat.Left += FinishEventTask;
            tea = new TeaView(root.Q("Tea"), root.Q("TeaSpill"), sounds);
            tea.Removed += FinishEventTask;
            tea.Spilled += ticket.Soak;

            cinkoButton = root.Q("CinkoButton");
            root.Q<Button>("CinkoButton").clicked += () => Send(new PlayerCommand { type = CommandType.ClaimCinko });
            root.Q<Button>("TombalaButton").clicked += () => Send(new PlayerCommand { type = CommandType.ClaimTombala });
            for (int index = 0; index < HandSize; index++)
            {
                int cardIndex = index;
                handCards[index] = new PowerCardView(root.Q<Button>("HandCard" + index));
                handCards[index].Clicked += () => OnHandCardClicked(cardIndex);
                handCards[index].Hovered += isHovered => OnHandCardHovered(cardIndex, isHovered);
            }
            for (int index = 0; index < DrawChoiceCount; index++)
            {
                int choiceIndex = index;
                drawChoiceButtons[index] = root.Q<Button>("DrawChoice" + index);
                drawChoiceButtons[index].clicked += () => OnDrawChoiceClicked(choiceIndex);
            }

            var playAgain = root.Q<Button>("PlayAgainButton");
            var backToLobby = root.Q<Button>("BackToLobbyButton");
            playAgain.clicked += () => hostRoom?.StartMatch();
            backToLobby.clicked += () => hostRoom?.ReturnToLobby();
            playAgainButton = playAgain;
            backToLobbyButton = backToLobby;
            root.Q<Button>("ResultLeaveButton").clicked += () => LeaveRequested?.Invoke();
            ClearMatch();
        }

        // ---------------------------------------------------------------- Odaya bağlanma

        /// <summary>Gösterilecek bir el var mı? Elin ortasında gelen oyuncuda sonraki ele kadar yoktur.</summary>
        public bool HasMatch => snapshot != null;

        public void SetVisible(bool isVisible) => SetVisible(root, isVisible);

        /// <summary>Yeni bir odaya bağlanır, eskisini bırakır.</summary>
        public void Bind(IRoomSession newSession)
        {
            Unbind();
            session = newSession;
            hostRoom = newSession as HostRoom;
            session.SnapshotReceived += OnSnapshotReceived;
            session.EventReceived += OnEventReceived;
            SetVisible(playAgainButton, hostRoom != null);
            SetVisible(backToLobbyButton, hostRoom != null);
        }

        public void Unbind()
        {
            ClearMatch();
            if (session == null) return;
            session.SnapshotReceived -= OnSnapshotReceived;
            session.EventReceived -= OnEventReceived;
            session = null;
            hostRoom = null;
        }

        /// <summary>Biten elden ekranda iz bırakmaz.</summary>
        public void ClearMatch()
        {
            snapshot = null;
            selectedCardIndex = NoSelection;
            banner.Hide();
            result.Hide();
            ShowEventScenery(HouseEventType.None);
            drawnStones.Clear();
            fuse.PutOut();
            preview.Close();
            settings.Close();
            rules.Close();
            ticketTable.Close();
            areTicketsDealt = false;
            ticket.SetDealt(false);
            sounds.StopLoop(SoundNames.FuseBurn);
            confetti.RemoveFromClassList("confetti--falling");
        }

        void Send(PlayerCommand command) => session?.Send(command);

        // ---------------------------------------------------------------- Gelen durum

        void OnSnapshotReceived(MatchSnapshot newSnapshot)
        {
            bool isNewMatch = snapshot != null && snapshot.phase == MatchPhase.Finished && newSnapshot.phase != MatchPhase.Finished;
            if (isNewMatch) ClearMatch();
            bool isFirstSnapshot = snapshot == null;
            snapshot = newSnapshot;
            if (isFirstSnapshot && snapshot.isLocalPlayerReading) rules.Open(snapshot);
            if (rules.IsOpen) RefreshRules();
            if (!rules.IsOpen) RefreshTicketTable();
            if (selectedCardIndex >= snapshot.hand.Length || snapshot.phase != MatchPhase.Drawing) selectedCardIndex = NoSelection;
            Refresh();
        }

        void OnEventReceived(MatchEvent matchEvent)
        {
            if (snapshot == null) return;
            if (matchEvent.type == MatchEventType.NumberDrawn) StirBag();
            if (matchEvent.type == MatchEventType.HandfulCleared) RummageLater();
            if (matchEvent.type == MatchEventType.WrongMark) ticket.FlashWrong(matchEvent.number);
            if (!rules.IsOpen) PlayEffects(matchEvent); // kuralları hâlâ okuyana arkadan ses gelmesin
        }

        void RefreshRules()
        {
            rules.Refresh(snapshot);
            if (!rules.CanClose(snapshot)) return;
            rules.Close();
        }

        /// <summary>Kağıtlar ortadayken masa görünür. Seçim bitince herkes kağıdını önüne çeker, el başlar.</summary>
        void RefreshTicketTable()
        {
            if (snapshot.phase == MatchPhase.PickingTickets) { ticketTable.Show(snapshot); return; }
            ticketTable.Close();
            if (areTicketsDealt || snapshot.phase == MatchPhase.Finished) return;
            areTicketsDealt = true;
            DealTickets();
        }

        void Refresh()
        {
            PowerCardType selectedCard = SelectedCard();
            PlayerSummary self = Array.Find(snapshot.players, player => player.playerId == snapshot.localPlayerId);

            ticket.SetColor(self.ticketColor);
            ticket.Show(snapshot.ticketCells, snapshot.markedCells, self.isFogged, snapshot.lockSeconds > 0f);
            drawnStones.Show(snapshot);
            fuse.Show(snapshot);
            preview.Refresh(snapshot);
            ticket.SetPicking(PowerCards.NeedsOwnNumber(selectedCard));
            rivals.Show(snapshot, PowerCards.NeedsTarget(selectedCard));
            scoreLabel.text = self.score + " puan";
            selfIcons.Show(self, snapshot);
            clockLabel.text = TimeText(snapshot.secondsPlayed);
            roundLabel.text = snapshot.roundNumber + ". el";
            cinkoButton.EnableInClassList("sign--spent", snapshot.secondCinkoPlayerId != "");
            RefreshEventNote();
            ShowEventScenery(snapshot.phase == MatchPhase.Finished ? HouseEventType.None : snapshot.activeEvent);

            for (int index = 0; index < scatteredStones.Count; index++)
                scatteredStones[index].EnableInClassList("scattered--hidden", index >= snapshot.scatteredStoneCount);

            SetVisible(fallenTag, snapshot.fallenSeconds > 0f && snapshot.scatteredStoneCount > 0);
            fallenLabel.text = "Nereden düştü?  " + Mathf.CeilToInt(snapshot.fallenSeconds);
            SetVisible(lockTag, snapshot.lockSeconds > 0f && snapshot.phase == MatchPhase.Drawing);
            lockLabel.text = "BEKLE  " + Mathf.CeilToInt(snapshot.lockSeconds);
            for (int index = 0; index < HandSize; index++) handCards[index].Show(CardAt(snapshot.hand, index), index == selectedCardIndex);
            RefreshCardTip(selectedCard);
            RefreshDrawChoice();
            if (snapshot.phase == MatchPhase.Finished) result.Show(snapshot);
        }

        void RefreshCardTip(PowerCardType selectedCard)
        {
            if (PowerCards.NeedsTarget(selectedCard)) cardTipLabel.text = "Kime?";
            else if (PowerCards.NeedsOwnNumber(selectedCard)) cardTipLabel.text = "Hangi sayı?";
            else cardTipLabel.text = GameTexts.CardDescription(CardAt(snapshot.hand, hoveredCardIndex));
        }

        // ---------------------------------------------------------------- Bohça ve taş

        void StirBag()
        {
            bag.AddToClassList("bag--stirred");
            bag.schedule.Execute(() => bag.RemoveFromClassList("bag--stirred")).StartingIn(BagStirMilliseconds);
        }

        /// <summary>Avuç bitti: biraz sonra el yeniden bohçaya girer.</summary>
        void RummageLater()
        {
            bag.schedule.Execute(() =>
            {
                if (snapshot == null || snapshot.phase != MatchPhase.Drawing || snapshot.remainingNumberCount == 0) return;
                sounds.Play(SoundNames.BagRummage);
                StirBag();
            }).StartingIn(RummageDelayMilliseconds);
        }

        void DealTickets()
        {
            root.schedule.Execute(() => ticket.SetDealt(true)).StartingIn(DealDelayMilliseconds);
            for (int index = 0; index < snapshot.players.Length; index++)
                root.schedule.Execute(() => sounds.Play(SoundNames.TicketDeal)).StartingIn(index * DealSoundSpacingMilliseconds);
            RummageLater();
            root.schedule.Execute(AnnounceStartingCards).StartingIn(StartingCardsDelayMilliseconds);
        }

        /// <summary>Herkes ele özel kartla başlar: kartı sağ altta fark etmeyen de görsün.</summary>
        void AnnounceStartingCards()
        {
            if (snapshot == null || snapshot.hand.Length == 0) return;
            sounds.Play(SoundNames.CardWin);
            string cardNames = string.Join(" ve ", Array.ConvertAll(snapshot.hand, GameTexts.CardName));
            banner.Show((snapshot.hand.Length == 1 ? "Kartın: " : "Kartların: ") + cardNames, BannerView.Good);
        }

        void ClosePreview()
        {
            preview.Close();
            sounds.Play(SoundNames.TicketPreviewClose);
        }

        void RefreshDrawChoice()
        {
            bool isChoosing = snapshot.phase == MatchPhase.Drawing && snapshot.drawChoices.Length == DrawChoiceCount;
            SetVisible(drawChoiceOverlay, isChoosing);
            if (!isChoosing) return;
            for (int index = 0; index < DrawChoiceCount; index++)
            {
                int number = snapshot.drawChoices[index];
                drawChoiceButtons[index].Q<Label>().text = StoneText.Of(number);
            }
        }

        static string TimeText(float seconds)
        {
            int wholeSeconds = Mathf.FloorToInt(seconds);
            return wholeSeconds / 60 + ":" + (wholeSeconds % 60).ToString("00");
        }

        // ---------------------------------------------------------------- Olaylar

        /// <summary>Taşların üstündeki haber kağıdı: bu avuç bitince olacak olay.</summary>
        void RefreshEventNote()
        {
            string text = snapshot.activeEvent == HouseEventType.Greeting ? "HERKESİ TEBRİK ET" : GameTexts.EventAnnouncement(snapshot.announcedEvent);
            eventNote.EnableInClassList("event-note--hidden", text == "" || snapshot.phase == MatchPhase.Finished);
            if (text != "") eventNoteLabel.text = text;
            if (snapshot.activeEvent != HouseEventType.Midnight) return;
            string secondsText = Mathf.CeilToInt(snapshot.secondsToNextStep).ToString();
            if (midnightNumber.text != secondsText) sounds.Play(SoundNames.MidnightTick);
            midnightNumber.text = secondsText;
        }

        /// <summary>Olayın ekrandaki eşyası: kedi, çay, karanlık, geri sayım. Sadece olay değişince çalışır.</summary>
        void ShowEventScenery(HouseEventType houseEvent)
        {
            if (shownEvent == houseEvent) return;
            shownEvent = houseEvent;
            bool isTaskOpen = snapshot != null && !snapshot.isLocalEventTaskDone;
            if (houseEvent == HouseEventType.Cat && isTaskOpen) cat.Arrive(); else cat.GoAway();
            if (houseEvent == HouseEventType.Tea && isTaskOpen) tea.Arrive(); else tea.GoAway();
            ticket.Dry();
            darkness.SetOn(houseEvent == HouseEventType.PowerCut);
            SetVisible(midnightOverlay, houseEvent == HouseEventType.Midnight);
        }

        void FinishEventTask(bool isClean) => Send(new PlayerCommand { type = CommandType.FinishEventTask, number = isClean ? 1 : 0 });

        /// <summary>Ses, damga yazısı ve sarsıntı. Oyunun gidişini değiştirmez.</summary>
        void PlayEffects(MatchEvent matchEvent)
        {
            string player = GameTexts.NameOf(matchEvent.playerId, snapshot);
            bool isMine = matchEvent.playerId == snapshot.localPlayerId;
            bool isAgainstMe = matchEvent.targetPlayerId == snapshot.localPlayerId;
            float volume = isMine || isAgainstMe ? 1f : OthersVolume;
            switch (matchEvent.type)
            {
                case MatchEventType.HandfulDrawn:
                    sounds.Play(SoundNames.FuseLight);
                    sounds.StartLoop(SoundNames.FuseBurn, FuseVolume);
                    break;
                case MatchEventType.NumberDrawn:
                    sounds.Play(SoundNames.StoneOut, 0.7f);
                    sounds.Play(matchEvent.number == 0 ? SoundNames.UncleRiddle : SoundNames.StoneReveal);
                    break;
                case MatchEventType.HandfulCleared:
                    sounds.StopLoop(SoundNames.FuseBurn);
                    if (matchEvent.number == 0) break;
                    sounds.Play(SoundNames.FuseEnd);
                    sounds.Play(SoundNames.StoneReturn);
                    break;
                case MatchEventType.StoneMissed: sounds.Play(SoundNames.StoneMissed); break;
                case MatchEventType.WrongMark: sounds.Play(SoundNames.WrongMark); break;
                case MatchEventType.StoneLost:
                    sounds.Play(matchEvent.playerId == "" ? SoundNames.StoneMissed : SoundNames.CardEraser);
                    break;
                case MatchEventType.StoneFell:
                    sounds.Play(SoundNames.StoneReturn);
                    banner.Show("Kedi bir taşını düşürdü, yerini bul", BannerView.Attack);
                    break;
                case MatchEventType.GreetingMissed:
                    sounds.Play(SoundNames.StoneMissed);
                    banner.Show("Ayıp ettin, " + matchEvent.number + " taşın gitti", BannerView.Bad);
                    break;
                case MatchEventType.PlayerGreeted: sounds.Play(SoundNames.Greet, OthersVolume); break;
                case MatchEventType.ClaimLate: banner.Show("Geç kaldın", BannerView.Bad); break;
                case MatchEventType.ClaimAccepted:
                    sounds.Play(matchEvent.claim == ClaimType.Tombala ? SoundNames.Tombala : SoundNames.Cinko);
                    if (matchEvent.claim != ClaimType.Tombala) banner.Show(player + ": " + GameTexts.ClaimName(matchEvent.claim) + "!", BannerView.Good);
                    break;
                case MatchEventType.ClaimFalse:
                    sounds.Play(SoundNames.FalseClaim, volume);
                    banner.Show(isMine ? "Boşuna bağırdın" : player + " boşuna bağırdı", BannerView.Bad);
                    break;
                case MatchEventType.CardPlayed:
                    PlayCardSounds(matchEvent.card, isAgainstMe, volume);
                    if (!isAgainstMe) break;
                    banner.Show(player + " sana " + GameTexts.CardName(matchEvent.card) + " attı", BannerView.Attack);
                    ticket.Shake();
                    break;
                case MatchEventType.AttackBlocked:
                    sounds.Play(SoundNames.CardShield, volume);
                    if (isAgainstMe) banner.Show("Kalkanın tuttu", BannerView.Good);
                    break;
                case MatchEventType.EventAnnounced: sounds.Play(SoundNames.EventAnnounce); break;
                case MatchEventType.EventStarted: PlayEventStart(matchEvent.houseEvent); break;
                case MatchEventType.EventWon:
                    if (!isMine) break;
                    sounds.Play(SoundNames.CardWin);
                    banner.Show(GameTexts.EventReward(matchEvent), BannerView.Good);
                    break;
                case MatchEventType.EventLost:
                    banner.Show(GameTexts.EventLoss((EventLossReason)matchEvent.number), BannerView.Bad);
                    break;
                case MatchEventType.EventEnded:
                    if (matchEvent.houseEvent == HouseEventType.Midnight) CelebrateNewYear();
                    if (matchEvent.houseEvent == HouseEventType.PowerCut) sounds.Play(SoundNames.PowerBack);
                    break;
            }
        }

        void PlayCardSounds(PowerCardType card, bool isAgainstMe, float volume)
        {
            sounds.Play(SoundNames.CardPlay, volume);
            if (isAgainstMe) sounds.Play(SoundNames.AttackHit);
            switch (card)
            {
                case PowerCardType.Fog: sounds.Play(SoundNames.CardFog, volume); break;
                case PowerCardType.Shield: sounds.Play(SoundNames.CardShield, volume); break;
                case PowerCardType.Joker: sounds.Play(SoundNames.CardJoker, volume); break;
            }
        }

        /// <summary>Kedi ve çay kendi seslerini kendileri çalar.</summary>
        void PlayEventStart(HouseEventType houseEvent)
        {
            switch (houseEvent)
            {
                case HouseEventType.TableShake:
                    sounds.Play(SoundNames.TableShake);
                    ticket.Shake();
                    banner.Show("Düşen taşlarını geri koy", BannerView.Attack);
                    break;
                case HouseEventType.PowerCut: sounds.Play(SoundNames.PowerCut); break;
                case HouseEventType.Greeting: banner.Show("Soldaki herkesin kartına bas", BannerView.Attack); break;
            }
        }

        void CelebrateNewYear()
        {
            sounds.Play(SoundNames.Midnight);
            banner.Show("Mutlu yıllar! Puanlar x2", BannerView.Good);
            confetti.AddToClassList("confetti--falling");
        }

        // ---------------------------------------------------------------- Oyuncunun tıklamaları

        PowerCardType SelectedCard() => CardAt(snapshot.hand, selectedCardIndex);
        static PowerCardType CardAt(PowerCardType[] cards, int index) => index >= 0 && index < cards.Length ? cards[index] : PowerCardType.None;

        void OnHandCardClicked(int cardIndex)
        {
            PowerCardType card = CardAt(snapshot.hand, cardIndex);
            if (card == PowerCardType.None || snapshot.phase != MatchPhase.Drawing) return;
            if (PowerCards.NeedsTarget(card) || PowerCards.NeedsOwnNumber(card))
            {   // hedef ya da sayı bekler; aynı karta ikinci basış vazgeçer
                selectedCardIndex = selectedCardIndex == cardIndex ? NoSelection : cardIndex;
                Refresh();
                return;
            }
            PlayCard(new PlayerCommand { type = CommandType.PlayCard, cardIndex = cardIndex });
        }

        void OnHandCardHovered(int cardIndex, bool isHovered)
        {
            hoveredCardIndex = isHovered ? cardIndex : NoSelection;
            if (snapshot != null) RefreshCardTip(SelectedCard());
        }

        /// <summary>Saldırı kartı seçiliyse hedef odur. Tebrikleşmede tebrik edilir, başka zaman kartı büyütülür.</summary>
        void OnRivalClicked(string rivalPlayerId)
        {
            if (!PowerCards.NeedsTarget(SelectedCard()))
            {
                PlayerSummary rival = Array.Find(snapshot.players, player => player.playerId == rivalPlayerId);
                if (snapshot.activeEvent == HouseEventType.Greeting && !rival.isGreeted)
                {
                    sounds.Play(SoundNames.Greet);
                    Send(new PlayerCommand { type = CommandType.GreetPlayer, targetPlayerId = rivalPlayerId });
                    return;
                }
                preview.Open(rivalPlayerId, snapshot);
                sounds.Play(SoundNames.TicketPreview);
                return;
            }
            PlayCard(new PlayerCommand { type = CommandType.PlayCard, cardIndex = selectedCardIndex, targetPlayerId = rivalPlayerId });
        }

        /// <summary>Kedi ya da çay hâlâ kartın üstünde: taş alınamaz.</summary>
        bool IsTicketCovered => !snapshot.isLocalEventTaskDone && (snapshot.activeEvent == HouseEventType.Cat || snapshot.activeEvent == HouseEventType.Tea);

        /// <summary>Karttaki sayıya ya da masadaki taşa basmak aynı şeydir.</summary>
        void OnNumberClicked(int number)
        {
            if (snapshot == null) return;
            if (PowerCards.NeedsOwnNumber(SelectedCard()))
            {
                PlayCard(new PlayerCommand { type = CommandType.PlayCard, cardIndex = selectedCardIndex, number = number });
                return;
            }
            if (IsTicketCovered)
            {
                banner.Show(snapshot.activeEvent == HouseEventType.Cat ? "Önce kediyi okşa" : "Önce çayı kaldır", BannerView.Bad);
                return;
            }
            if (Array.IndexOf(snapshot.lostOpenNumbers, number) >= 0)
            {
                banner.Show("O taş gitti, tekrar çıkmasını bekle", BannerView.Bad);
                return;
            }
            int cell = Array.IndexOf(snapshot.ticketCells, number); // masadaki taşa basıldıysa kartta olmayabilir
            bool canMark = snapshot.phase != MatchPhase.Finished && snapshot.lockSeconds <= 0f;
            if (canMark && cell >= 0 && !snapshot.markedCells[cell]) sounds.Play(SoundNames.StonePlace);
            Send(new PlayerCommand { type = CommandType.MarkNumber, number = number });
        }

        void PlayCard(PlayerCommand command)
        {
            selectedCardIndex = NoSelection;
            Send(command);
        }

        void OnDrawChoiceClicked(int choiceIndex)
        {
            if (choiceIndex < snapshot.drawChoices.Length)
                Send(new PlayerCommand { type = CommandType.ChooseDrawNumber, number = snapshot.drawChoices[choiceIndex] });
        }

        static void SetVisible(VisualElement element, bool isVisible) => element.style.display = isVisible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
