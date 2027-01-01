using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace Tombala.Session
{
    /// <summary>
    /// Aynı bilgisayarda iki pencereyle deneme için bağlantı. Steam aynı hesabı kendine bağlamadığından bu gerekiyor.
    /// Sadece 127.0.0.1'i dinler, dışarıdan kimse bağlanamaz. Paket: 4 bayt uzunluk + içerik.
    /// </summary>
    sealed class LoopbackConnection
    {
        const int MaxPacketBytes = 256 * 1024;
        readonly TcpClient client;
        readonly NetworkStream stream;
        readonly MemoryStream received = new MemoryStream();
        readonly byte[] buffer = new byte[16 * 1024];
        public bool IsOpen { get; private set; } = true;

        public LoopbackConnection(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;
            stream = client.GetStream();
        }

        public void Send(byte[] packet)
        {
            if (!IsOpen) return;
            try
            {
                stream.Write(BitConverter.GetBytes(packet.Length), 0, 4);
                stream.Write(packet, 0, packet.Length);
            }
            catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException) { Close(); }
        }

        /// <summary>Tamamlanmış paketleri döndürür. Karşı taraf kapattıysa kalanları verip IsOpen'ı false yapar.</summary>
        public List<byte[]> ReadPackets()
        {
            bool isRemoteClosed = false;
            try
            {
                while (IsOpen && client.Client.Poll(0, SelectMode.SelectRead))
                {
                    int count = stream.Read(buffer, 0, buffer.Length);
                    if (count == 0) { isRemoteClosed = true; break; }
                    received.Write(buffer, 0, count);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is SocketException || exception is ObjectDisposedException) { isRemoteClosed = true; }

            List<byte[]> packets = TakeCompletePackets();
            if (isRemoteClosed) Close();
            return packets;
        }

        List<byte[]> TakeCompletePackets()
        {
            var packets = new List<byte[]>();
            byte[] bytes = received.GetBuffer();
            int position = 0, length = (int)received.Length;
            while (length - position >= 4)
            {
                int packetLength = BitConverter.ToInt32(bytes, position);
                if (packetLength < 0 || packetLength > MaxPacketBytes) { Close(); return packets; }
                if (length - position - 4 < packetLength) break;
                var packet = new byte[packetLength];
                Buffer.BlockCopy(bytes, position + 4, packet, 0, packetLength);
                packets.Add(packet);
                position += 4 + packetLength;
            }
            if (position > 0)
            {
                Buffer.BlockCopy(bytes, position, bytes, 0, length - position);
                received.SetLength(length - position);
                received.Position = received.Length;
            }
            return packets;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            client.Close();
        }
    }

    public sealed class LoopbackHostTransport : IHostTransport
    {
        public const int Port = 47115;

        public event Action<string> PeerDisconnected;
        public event Action<string, byte[]> PacketReceived;

        readonly TcpListener listener = new TcpListener(IPAddress.Loopback, Port);
        readonly Dictionary<string, LoopbackConnection> connections = new Dictionary<string, LoopbackConnection>();
        int nextPeerNumber = 1;

        public LoopbackHostTransport() => listener.Start();

        public void Poll()
        {
            while (listener.Pending()) connections["pencere" + nextPeerNumber++] = new LoopbackConnection(listener.AcceptTcpClient());
            foreach (string peerId in new List<string>(connections.Keys))
            {
                if (!connections.TryGetValue(peerId, out LoopbackConnection connection)) continue;
                foreach (byte[] packet in connection.ReadPackets()) PacketReceived?.Invoke(peerId, packet);
                if (!connection.IsOpen && connections.Remove(peerId)) PeerDisconnected?.Invoke(peerId);
            }
        }

        public void Send(string peerId, byte[] packet)
        {
            if (connections.TryGetValue(peerId, out LoopbackConnection connection)) connection.Send(packet);
        }

        public void Disconnect(string peerId)
        {
            if (!connections.TryGetValue(peerId, out LoopbackConnection connection)) return;
            connections.Remove(peerId);
            connection.Close();
        }

        public void Close()
        {
            listener.Stop();
            foreach (LoopbackConnection connection in connections.Values) connection.Close();
            connections.Clear();
        }
    }

    public sealed class LoopbackClientTransport : IClientTransport
    {
        public event Action Connected;
        public event Action Disconnected;
        public event Action<byte[]> PacketReceived;

        LoopbackConnection connection;
        bool isFinished;

        public void Poll()
        {
            if (isFinished) return;
            if (connection == null)
            {
                var client = new TcpClient();
                try { client.Connect(IPAddress.Loopback, LoopbackHostTransport.Port); } // aynı makine: ya hemen bağlanır ya hemen reddedilir
                catch (SocketException) { isFinished = true; client.Close(); Disconnected?.Invoke(); return; }
                connection = new LoopbackConnection(client);
                Connected?.Invoke();
            }
            foreach (byte[] packet in connection.ReadPackets()) PacketReceived?.Invoke(packet);
            if (connection.IsOpen || isFinished) return;
            isFinished = true;
            Disconnected?.Invoke();
        }

        public void Send(byte[] packet) => connection?.Send(packet);

        public void Close()
        {
            isFinished = true;
            connection?.Close();
        }
    }
}
