using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;
using Tombala.Session;

namespace Tombala.Steam
{
    /// <summary>Host'un Steam bağlantısı. Trafik Steam'in aktarma sunucularından geçer: port açmak gerekmez, IP adresleri görünmez.</summary>
    public sealed class SteamHostTransport : IHostTransport
    {
        const int MaxMessagesPerPoll = 64;

        public event Action<string> PeerDisconnected;
        public event Action<string, byte[]> PacketReceived;

        readonly HostSocket socket;
        readonly Dictionary<string, Connection> connections = new Dictionary<string, Connection>();

        /// <summary>Facepunch bu sınıfı kendisi yaratır, sahibini sonradan öğrenir.</summary>
        public sealed class HostSocket : SocketManager
        {
            public SteamHostTransport Owner;

            public override void OnConnected(Connection connection, ConnectionInfo info)
            {
                base.OnConnected(connection, info);
                Owner?.AddPeer(PeerIdOf(info.Identity), connection);
            }

            public override void OnDisconnected(Connection connection, ConnectionInfo info)
            {
                base.OnDisconnected(connection, info);
                Owner?.RemovePeer(PeerIdOf(info.Identity), connection);
            }

            public override void OnMessage(Connection connection, NetIdentity identity, IntPtr data, int size, long messageNumber, long receiveTime, int channel)
            {
                Owner?.PacketReceived?.Invoke(PeerIdOf(identity), CopyBytes(data, size));
            }
        }

        public SteamHostTransport()
        {
            socket = SteamNetworkingSockets.CreateRelaySocket<HostSocket>();
            socket.Owner = this;
        }

        static string PeerIdOf(NetIdentity identity) => identity.SteamId.Value.ToString();

        internal static byte[] CopyBytes(IntPtr data, int size)
        {
            var bytes = new byte[size];
            Marshal.Copy(data, bytes, 0, size);
            return bytes;
        }

        void AddPeer(string peerId, Connection connection)
        {
            // Oyunu çöküp geri gelen oyuncunun eski bağlantısı hâlâ açık görünebilir: yenisi onun yerine geçer
            if (connections.TryGetValue(peerId, out Connection oldConnection)) oldConnection.Close();
            connections[peerId] = connection;
        }

        void RemovePeer(string peerId, Connection connection)
        {
            if (!connections.TryGetValue(peerId, out Connection current) || current.Id != connection.Id) return;
            connections.Remove(peerId);
            PeerDisconnected?.Invoke(peerId);
        }

        public void Poll()
        {
            if (SteamClient.IsValid) socket.Receive(MaxMessagesPerPoll);
        }

        public void Send(string peerId, byte[] packet)
        {
            if (SteamClient.IsValid && connections.TryGetValue(peerId, out Connection connection)) connection.SendMessage(packet, SendType.Reliable);
        }

        public void Disconnect(string peerId)
        {
            if (!connections.TryGetValue(peerId, out Connection connection)) return;
            connections.Remove(peerId);
            connection.Close(true); // true: son mesaj (sebep) gitsin, sonra kapansın
        }

        public void Close()
        {
            if (!SteamClient.IsValid) return;
            foreach (Connection connection in connections.Values) connection.Close(true);
            connections.Clear();
            socket.Close();
        }
    }

    /// <summary>Katılan oyuncunun Steam bağlantısı.</summary>
    public sealed class SteamClientTransport : IClientTransport
    {
        const int MaxMessagesPerPoll = 64;

        public event Action Connected;
        public event Action Disconnected;
        public event Action<byte[]> PacketReceived;

        readonly HostConnection connection;

        public sealed class HostConnection : ConnectionManager
        {
            public SteamClientTransport Owner;

            public override void OnConnected(ConnectionInfo info)
            {
                base.OnConnected(info);
                Owner?.Connected?.Invoke();
            }

            public override void OnDisconnected(ConnectionInfo info)
            {
                base.OnDisconnected(info);
                Owner?.Disconnected?.Invoke();
            }

            public override void OnMessage(IntPtr data, int size, long messageNumber, long receiveTime, int channel)
            {
                Owner?.PacketReceived?.Invoke(SteamHostTransport.CopyBytes(data, size));
            }
        }

        public SteamClientTransport(ulong hostSteamId)
        {
            connection = SteamNetworkingSockets.ConnectRelay<HostConnection>(hostSteamId);
            connection.Owner = this;
        }

        public void Poll()
        {
            if (SteamClient.IsValid) connection.Receive(MaxMessagesPerPoll);
        }

        public void Send(byte[] packet)
        {
            if (SteamClient.IsValid) connection.Connection.SendMessage(packet, SendType.Reliable);
        }

        public void Close()
        {
            connection.Owner = null;
            if (SteamClient.IsValid) connection.Close();
        }
    }
}
