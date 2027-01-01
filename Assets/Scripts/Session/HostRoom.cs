using System;
using System.Collections.Generic;
using Tombala.Rules;

namespace Tombala.Session
{
    /// <summary>
    /// Odayı kuranın bilgisayarında çalışan oda. Hakem (TombalaMatch) ve botlar buradadır, herkese durumu bu yollar.
    /// Taşıyıcı verilmezse tek kişilik oyundur: aynı kod, sadece kimse bağlanamaz.
    /// Elin ortasında kopan oyuncunun yerine bot oynar; geri gelirse kartını geri alır.
    /// </summary>
    public sealed class HostRoom : IRoomSession
    {
        const int MinPlayersToStart = 2;
        const int MaxNameLength = 22;
        const int SecondsPerHandfulStep = 10, MinSecondsPerHandful = 20, MaxSecondsPerHandful = 90;
        const float SecondsBetweenLocalSnapshots = 0.1f;
        const float SecondsBetweenRemoteSnapshots = 1f; // olaylar bunu beklemez; aradaki sayaçları ClientRoom ilerletir
        const float SecondsBetweenChangedSnapshots = 0.1f;
        const float SecondsToWaitForReaders = 60f; // biri hazır olduktan sonra; bilgisayar başında olmayan masayı kilitlemesin
        const float SecondsBetweenRounds = 12f;
        const string BotIdPrefix = "bot";
        static readonly string[] BotNames = { "Nermin Teyze", "Hayri Dayı", "Bakkal Cemal", "Komşu Şükran", "Enişte", "Pelin", "Apartman Görevlisi" };

        public event Action<RoomState> RoomChanged;
        public event Action<MatchSnapshot> SnapshotReceived;
        public event Action<MatchEvent> EventReceived;
        public event Action<string> Closed { add { } remove { } } // odanın sahibi biziz: bize kapanmaz

        public bool IsHost => true;
        public RoomState Room => CreateRoomState(localPlayerId);
        public bool CanStart => members.Count >= MinPlayersToStart;

        readonly string localPlayerId;
        readonly string joinKey;
        readonly IHostTransport transport;
        readonly PacketCodec codec;
        readonly Random random = new Random();
        readonly List<RoomMember> members = new List<RoomMember>();
        readonly Dictionary<string, BotPlayer> bots = new Dictionary<string, BotPlayer>();
        readonly Queue<(MatchEvent matchEvent, string onlyForPlayerId)> waitingEvents = new Queue<(MatchEvent, string)>();

        /// <summary>Kural ekranında olan oyuncular. Boşalınca el başlar.</summary>
        readonly HashSet<string> readingPlayerIds = new HashSet<string>();
        float secondsSinceFirstReady;
        bool isSomeoneReady;

        TombalaMatch match;

        /// <summary>Lobide seçilen el sayısı. 0: elle seçilmedi, masadaki kişi sayısına göre belirlenir.</summary>
        int chosenRoundCount;
        int roundNumber, roundCountOfGame;
        float secondsToNextRound, secondsPlayed;
        readonly Dictionary<string, List<PowerCardType>> carriedHands = new Dictionary<string, List<PowerCardType>>();

        bool houseEventsEnabled = true;
        int secondsPerHandful = 60;
        float secondsToLocalSnapshot, secondsToRemoteSnapshot, secondsSinceRemoteSnapshot;
        bool hasUnsentChange;

        public HostRoom(string localPlayerId, string localDisplayName, IHostTransport transport = null, IJsonConverter json = null, string joinKey = "")
        {
            this.localPlayerId = localPlayerId;
            this.joinKey = joinKey;
            members.Add(new RoomMember { playerId = localPlayerId, displayName = CleanName(localDisplayName), isHost = true, isReady = true });
            if (transport == null) return;
            this.transport = transport;
            codec = new PacketCodec(json);
            transport.PacketReceived += OnPacketReceived;
            transport.PeerDisconnected += OnPeerDisconnected;
        }

        // ---------------------------------------------------------------- Lobi

        int BotCount => members.FindAll(member => member.isBot).Count;

        public void ChangeBotCount(int change)
        {
            if (match != null) return;
            if (change > 0) AddBot();
            else if (change < 0) RemoveLastBot();
            BroadcastRoom();
        }

        public void ChangeSecondsPerHandful(int direction)
        {
            int newSeconds = secondsPerHandful + direction * SecondsPerHandfulStep;
            secondsPerHandful = Math.Max(MinSecondsPerHandful, Math.Min(MaxSecondsPerHandful, newSeconds));
            BroadcastRoom();
        }

        int RoundCount => chosenRoundCount > 0 ? chosenRoundCount : GameLength.RoundsFor(members.Count, secondsPerHandful);

        public void ChangeRoundCount(int direction)
        {
            chosenRoundCount = Math.Max(1, Math.Min(GameLength.MaxRounds, RoundCount + direction));
            BroadcastRoom();
        }

        public void ToggleHouseEvents()
        {
            houseEventsEnabled = !houseEventsEnabled;
            BroadcastRoom();
        }

        void AddBot()
        {
            if (members.Count >= MatchSettings.MaxPlayers || BotCount >= BotNames.Length) return;
            int nameIndex = Array.FindIndex(BotNames, name => !members.Exists(member => member.isBot && member.displayName == name));
            members.Add(new RoomMember { playerId = BotIdPrefix + nameIndex, displayName = BotNames[nameIndex], isBot = true, isReady = true });
        }

        bool RemoveLastBot()
        {
            int index = members.FindLastIndex(member => member.isBot);
            if (index < 0) return false;
            members.RemoveAt(index);
            return true;
        }

        public void SetReady(bool isReady) { } // masa sahibi hep hazır, başlatan zaten o

        void SetReady(string playerId, bool isReady)
        {
            RoomMember member = FindMember(playerId);
            if (member == null || match != null || member.isReady == isReady) return;
            member.isReady = isReady;
            BroadcastRoom();
        }

        RoomMember FindMember(string playerId) => members.Find(member => member.playerId == playerId);

        // ---------------------------------------------------------------- El

        bool IsRoundOver => match != null && match.Phase == MatchPhase.Finished;
        bool IsGameOver => IsRoundOver && roundNumber >= roundCountOfGame;

        /// <summary>Yeni oyun başlatır. İki el arasındaysa sıradaki eli beklemeden başlatır. Süren elin ortasında çalışmaz.</summary>
        public void StartMatch()
        {
            if (match != null && !IsRoundOver) return;
            if (IsRoundOver && !IsGameOver) { StartNextRound(); return; }
            bool isComingFromLobby = match == null; // "yeni oyun"da kurallar yeniden okunmaz
            EndMatch();
            if (!CanStart) { BroadcastRoom(); return; }

            foreach (RoomMember member in members) member.totalScore = 0;
            carriedHands.Clear();
            roundNumber = 1;
            secondsPlayed = 0f;
            roundCountOfGame = RoundCount;
            StartRound(isComingFromLobby);
        }

        /// <summary>Aynı oyunun sıradaki eli: kağıtlar yenilenir, puanlar ve eldeki özel kartlar kalır.</summary>
        void StartNextRound()
        {
            KeepScores();
            foreach (MatchPlayer player in match.Players) carriedHands[player.PlayerId] = new List<PowerCardType>(player.Hand);
            bots.Clear();
            waitingEvents.Clear();
            roundNumber++;
            StartRound(false);
        }

        void StartRound(bool shouldReadRules)
        {
            var settings = new MatchSettings { houseEventsEnabled = houseEventsEnabled, secondsPerHandful = secondsPerHandful };
            match = new TombalaMatch(settings, members.ConvertAll(member => (member.playerId, member.displayName)), random);
            foreach (RoomMember member in members)
            {
                MatchPlayer player = match.FindPlayer(member.playerId);
                player.StartingScore = member.totalScore;
                if (carriedHands.TryGetValue(member.playerId, out List<PowerCardType> hand)) player.Hand.AddRange(hand);
                if (member.isBot || !member.isConnected) AddBotControl(member.playerId);
                else if (shouldReadRules) readingPlayerIds.Add(member.playerId);
            }
            isSomeoneReady = false;
            secondsSinceFirstReady = 0f;
            secondsToNextRound = SecondsBetweenRounds;
            match.EventRaised += OnMatchEvent;
            match.Start();
            BroadcastRoom();
            Publish(true);
        }

        void TickBreakBetweenRounds(float deltaSeconds)
        {
            secondsToNextRound = Math.Max(0f, secondsToNextRound - deltaSeconds);
            if (secondsToNextRound <= 0f || IsNewYearClose) StartNextRound();
        }

        /// <summary>Yeni yıla el arasında girilmesin: geri sayım elin içinde yapılır.</summary>
        static bool IsNewYearClose
        {
            get
            {
                DateTime now = DateTime.Now;
                return (new DateTime(now.Year + 1, 1, 1) - now).TotalSeconds < 2 * SecondsBetweenRounds;
            }
        }

        public void ReturnToLobby()
        {
            if (match == null) return;
            EndMatch();
            BroadcastRoom();
        }

        void KeepScores()
        {
            foreach (MatchPlayer player in match.Players)
            {
                RoomMember member = FindMember(player.PlayerId);
                if (member != null) member.totalScore = player.Score;
            }
        }

        void EndMatch()
        {
            if (match == null) return;
            KeepScores();
            match = null;
            bots.Clear();
            readingPlayerIds.Clear();
            waitingEvents.Clear();
            members.RemoveAll(member => !member.isConnected); // elin ortasında kopup dönmeyenler
            foreach (RoomMember member in members) member.isReady = member.isBot || member.isHost;
        }

        void AddBotControl(string playerId) => bots[playerId] = new BotPlayer(match, playerId, random);

        void OnMatchEvent(MatchEvent matchEvent, string onlyForPlayerId) => waitingEvents.Enqueue((matchEvent, onlyForPlayerId));

        public void Send(PlayerCommand command) => HandleCommand(localPlayerId, command);

        void HandleCommand(string playerId, PlayerCommand command)
        {
            if (match == null) return;
            if (command != null && command.type == CommandType.ReadyToPlay) FinishReading(playerId);
            else if (readingPlayerIds.Count == 0) match.Handle(playerId, command);
            hasUnsentChange = true;
            secondsToLocalSnapshot = 0f; // kendi ekranımız bir sonraki karede tazelensin
        }

        void FinishReading(string playerId)
        {
            if (readingPlayerIds.Remove(playerId)) isSomeoneReady = true;
        }

        void TickReaders(float deltaSeconds)
        {
            if (!isSomeoneReady) return;
            secondsSinceFirstReady += deltaSeconds;
            if (secondsSinceFirstReady < SecondsToWaitForReaders) return;
            readingPlayerIds.Clear();
            hasUnsentChange = true;
        }

        MatchSnapshot CreateSnapshot(string playerId)
        {
            MatchSnapshot snapshot = match.CreateSnapshot(playerId);
            snapshot.readingPlayerCount = readingPlayerIds.Count;
            snapshot.isLocalPlayerReading = readingPlayerIds.Contains(playerId);
            snapshot.roundNumber = roundNumber;
            snapshot.roundCount = roundCountOfGame;
            snapshot.secondsToNextRound = secondsToNextRound;
            snapshot.secondsPlayed = secondsPlayed;
            return snapshot;
        }

        // ---------------------------------------------------------------- Zaman ve yayın

        public void Tick(float deltaSeconds)
        {
            transport?.Poll();
            if (match == null) return;

            if (readingPlayerIds.Count == 0 && !IsGameOver) secondsPlayed += deltaSeconds;
            if (readingPlayerIds.Count > 0) TickReaders(deltaSeconds);
            else if (IsRoundOver)
            {
                if (!IsGameOver) TickBreakBetweenRounds(deltaSeconds);
            }
            else
            {
                match.Tick(deltaSeconds);
                foreach (BotPlayer bot in bots.Values) bot.Tick(deltaSeconds);
            }

            secondsToLocalSnapshot -= deltaSeconds;
            secondsToRemoteSnapshot -= deltaSeconds;
            secondsSinceRemoteSnapshot += deltaSeconds;
            bool shouldSendToRemote = waitingEvents.Count > 0 || secondsToRemoteSnapshot <= 0f
                || hasUnsentChange && secondsSinceRemoteSnapshot >= SecondsBetweenChangedSnapshots;
            if (shouldSendToRemote || secondsToLocalSnapshot <= 0f) Publish(shouldSendToRemote);
        }

        /// <summary>Önce son durum, sonra olaylar: ekran olayı gösterirken güncel sayıları bilsin.</summary>
        void Publish(bool includeRemotePlayers)
        {
            var events = waitingEvents.ToArray();
            waitingEvents.Clear();
            if (includeRemotePlayers)
            {
                hasUnsentChange = false;
                secondsToRemoteSnapshot = SecondsBetweenRemoteSnapshots;
                secondsSinceRemoteSnapshot = 0f;
                foreach (RoomMember member in members)
                    if (IsRemote(member) && match.FindPlayer(member.playerId) != null) PublishTo(member.playerId, events);
            }

            secondsToLocalSnapshot = SecondsBetweenLocalSnapshots;
            SnapshotReceived?.Invoke(CreateSnapshot(localPlayerId));
            foreach ((MatchEvent matchEvent, string onlyForPlayerId) in events)
                if (onlyForPlayerId == null || onlyForPlayerId == localPlayerId) EventReceived?.Invoke(matchEvent);
        }

        void PublishTo(string playerId, (MatchEvent matchEvent, string onlyForPlayerId)[] events)
        {
            transport.Send(playerId, codec.Encode(PacketKind.Snapshot, CreateSnapshot(playerId)));
            foreach ((MatchEvent matchEvent, string onlyForPlayerId) in events)
                if (onlyForPlayerId == null || onlyForPlayerId == playerId) transport.Send(playerId, codec.Encode(PacketKind.Event, matchEvent));
        }

        static bool IsRemote(RoomMember member) => !member.isBot && !member.isHost && member.isConnected;

        void BroadcastRoom()
        {
            foreach (RoomMember member in members)
                if (IsRemote(member)) transport.Send(member.playerId, codec.Encode(PacketKind.Room, CreateRoomState(member.playerId)));
            RoomChanged?.Invoke(Room);
        }

        RoomState CreateRoomState(string playerId) => new RoomState
        {
            localPlayerId = playerId,
            isInMatch = match != null,
            houseEventsEnabled = houseEventsEnabled,
            secondsPerHandful = secondsPerHandful,
            roundCount = RoundCount,
            estimatedMinutes = GameLength.EstimateMinutes(members.Count, RoundCount, secondsPerHandful),
            members = members.ToArray()
        };

        // ---------------------------------------------------------------- Ağdan gelenler

        void OnPacketReceived(string peerId, byte[] packet)
        {
            try
            {
                switch (codec.KindOf(packet))
                {
                    case PacketKind.Hello: HandleHello(peerId, codec.Decode<HelloMessage>(packet)); break;
                    case PacketKind.Ready: SetReady(peerId, codec.Decode<ReadyMessage>(packet).isReady); break;
                    case PacketKind.Command:
                        if (FindMember(peerId) != null) HandleCommand(peerId, codec.Decode<PlayerCommand>(packet));
                        break;
                }
            }
            catch (Exception) // bozuk paket: gönderen kendi başına yansın, oda yıkılmasın
            {
                Reject(peerId, "Bozuk paket geldi, bağlantı kesildi.");
                OnPeerDisconnected(peerId);
            }
        }

        void HandleHello(string peerId, HelloMessage hello)
        {
            if (hello == null || hello.version != HelloMessage.CurrentVersion) { Reject(peerId, "Oyun sürümleriniz farklı. Herkes aynı sürümü açsın."); return; }
            if (hello.joinKey != joinKey) { Reject(peerId, "Bu odaya giriş iznin yok."); return; }

            RoomMember member = FindMember(peerId);
            if (member != null && member.isHost) { Reject(peerId, "Bu hesap zaten odada."); return; }
            if (member == null)
            {
                bool isFull = members.Count >= MatchSettings.MaxPlayers;
                if (isFull && (match != null || !RemoveLastBot())) { Reject(peerId, "Oda dolu."); return; } // lobide bot yerini insana bırakır
                member = new RoomMember { playerId = peerId };
                members.Add(member);
            }
            member.displayName = CleanName(hello.displayName);
            member.isConnected = true;
            if (bots.Remove(peerId)) match.FindPlayer(peerId).IsPlayedByBot = false; // geri döndü, kartını bottan alır
            hasUnsentChange = true;
            BroadcastRoom();
        }

        void Reject(string peerId, string reason)
        {
            transport.Send(peerId, codec.Encode(PacketKind.Closed, new ClosedMessage { reason = reason }));
            transport.Disconnect(peerId);
        }

        void OnPeerDisconnected(string peerId)
        {
            RoomMember member = FindMember(peerId);
            if (member == null || !member.isConnected || member.isHost) return;
            bool isPlaying = match != null && !IsGameOver && match.FindPlayer(peerId) != null;
            if (isPlaying)
            {
                member.isConnected = false;
                FinishReading(peerId);
                AddBotControl(peerId);
            }
            else members.Remove(member);
            BroadcastRoom();
        }

        public void Leave()
        {
            if (transport == null) return;
            foreach (RoomMember member in members)
                if (IsRemote(member)) transport.Send(member.playerId, codec.Encode(PacketKind.Closed, new ClosedMessage { reason = "Oda sahibi masadan kalktı." }));
            transport.PacketReceived -= OnPacketReceived;
            transport.PeerDisconnected -= OnPeerDisconnected;
            transport.Close();
        }

        /// <summary>Adın içindeki etiketler (örneğin boyut büyüten) ekranda çalışmasın, uzun ad taşmasın.</summary>
        static string CleanName(string name)
        {
            name = (name ?? "").Replace("<", "").Replace(">", "").Replace("\n", " ").Trim();
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);
            return name == "" ? "İsimsiz" : name;
        }
    }
}
