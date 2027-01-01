using System;
using Tombala.Rules;

namespace Tombala.Session
{
    /// <summary>Başkasının odasına katılanın tarafı. Karar vermez: komut yollar, host'tan geleni ekrana iletir.</summary>
    public sealed class ClientRoom : IRoomSession
    {
        const float ConnectTimeoutSeconds = 15f;
        const float SecondsBetweenRefreshes = 0.1f;

        public event Action<RoomState> RoomChanged;
        public event Action<MatchSnapshot> SnapshotReceived;
        public event Action<MatchEvent> EventReceived;
        public event Action<string> Closed;

        public bool IsHost => false;
        public RoomState Room { get; private set; }

        readonly IClientTransport transport;
        readonly PacketCodec codec;
        readonly HelloMessage hello;
        MatchSnapshot snapshot;
        float secondsWaiting, secondsToRefresh;
        bool isClosed;

        public ClientRoom(string displayName, IClientTransport transport, IJsonConverter json, string joinKey = "")
        {
            this.transport = transport;
            codec = new PacketCodec(json);
            hello = new HelloMessage { displayName = displayName, joinKey = joinKey };
            transport.Connected += OnConnected;
            transport.Disconnected += OnDisconnected;
            transport.PacketReceived += OnPacketReceived;
        }

        public void Tick(float deltaSeconds)
        {
            if (isClosed) return;
            transport.Poll();
            if (isClosed) return;
            if (Room == null)
            {
                secondsWaiting += deltaSeconds;
                if (secondsWaiting > ConnectTimeoutSeconds) Close("Odaya bağlanılamadı.");
                return;
            }
            AdvanceTimers(deltaSeconds);
        }

        /// <summary>Host saniyede bir durum yollar; aradaki geri sayımlar burada akar ki çubuk takılmasın.</summary>
        void AdvanceTimers(float deltaSeconds)
        {
            if (snapshot == null || !Room.isInMatch) return;
            bool isRunning = snapshot.readingPlayerCount == 0 && snapshot.phase != MatchPhase.Finished;
            if (!isRunning) return;
            snapshot.secondsPlayed += deltaSeconds;
            snapshot.secondsToNextStep = Math.Max(0f, snapshot.secondsToNextStep - deltaSeconds);
            snapshot.fallenSeconds = Math.Max(0f, snapshot.fallenSeconds - deltaSeconds);
            snapshot.lockSeconds = Math.Max(0f, snapshot.lockSeconds - deltaSeconds);
            secondsToRefresh -= deltaSeconds;
            if (secondsToRefresh > 0f) return;
            secondsToRefresh = SecondsBetweenRefreshes;
            SnapshotReceived?.Invoke(snapshot);
        }

        public void Send(PlayerCommand command)
        {
            if (!isClosed) transport.Send(codec.Encode(PacketKind.Command, command));
        }

        public void SetReady(bool isReady)
        {
            if (!isClosed) transport.Send(codec.Encode(PacketKind.Ready, new ReadyMessage { isReady = isReady }));
        }

        public void Leave()
        {
            isClosed = true;
            transport.Close();
        }

        void Close(string reason)
        {
            if (isClosed) return;
            Leave();
            Closed?.Invoke(reason);
        }

        void OnConnected() => transport.Send(codec.Encode(PacketKind.Hello, hello));
        void OnDisconnected() => Close(Room == null ? "Odaya bağlanılamadı." : "Bağlantı koptu.");

        void OnPacketReceived(byte[] packet)
        {
            if (isClosed) return;
            switch (codec.KindOf(packet))
            {
                case PacketKind.Room:
                    Room = codec.Decode<RoomState>(packet);
                    if (!Room.isInMatch) snapshot = null;
                    RoomChanged?.Invoke(Room);
                    break;
                case PacketKind.Snapshot:
                    snapshot = codec.Decode<MatchSnapshot>(packet);
                    secondsToRefresh = SecondsBetweenRefreshes;
                    SnapshotReceived?.Invoke(snapshot);
                    break;
                case PacketKind.Event: EventReceived?.Invoke(codec.Decode<MatchEvent>(packet)); break;
                case PacketKind.Closed: Close(codec.Decode<ClosedMessage>(packet).reason); break;
            }
        }
    }
}
