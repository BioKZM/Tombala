using System;
using System.Text;

namespace Tombala.Session
{
    /// <summary>Host'un ağ tarafı. Oyuncu kimliğini taşıyıcı verir (Steam'de doğrulanmış SteamID), oyuncunun beyanına güvenilmez.</summary>
    public interface IHostTransport
    {
        event Action<string> PeerDisconnected;
        event Action<string, byte[]> PacketReceived;

        /// <summary>Bekleyen paketleri okur. Her karede çağrılır, olaylar buradan tetiklenir.</summary>
        void Poll();
        void Send(string peerId, byte[] packet);
        void Disconnect(string peerId);
        void Close();
    }

    /// <summary>Odaya katılan oyuncunun ağ tarafı.</summary>
    public interface IClientTransport
    {
        event Action Connected;
        event Action Disconnected;
        event Action<byte[]> PacketReceived;

        void Poll();
        void Send(byte[] packet);
        void Close();
    }

    /// <summary>Nesne ile JSON arası çeviri. Oyunda JsonUtility kullanılır (UnityJsonConverter).</summary>
    public interface IJsonConverter
    {
        string ToJson(object value);
        T FromJson<T>(string json);
    }

    /// <summary>Paketin ilk baytı türü, gerisi JSON.</summary>
    public sealed class PacketCodec
    {
        readonly IJsonConverter json;
        public PacketCodec(IJsonConverter json) => this.json = json;

        public byte[] Encode(PacketKind kind, object body)
        {
            string text = json.ToJson(body);
            var packet = new byte[1 + Encoding.UTF8.GetByteCount(text)];
            packet[0] = (byte)kind;
            Encoding.UTF8.GetBytes(text, 0, text.Length, packet, 1);
            return packet;
        }

        public PacketKind KindOf(byte[] packet) => packet.Length == 0 ? 0 : (PacketKind)packet[0];
        public T Decode<T>(byte[] packet) => json.FromJson<T>(Encoding.UTF8.GetString(packet, 1, packet.Length - 1));
    }
}
