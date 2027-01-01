using System;
using Tombala.Rules;

namespace Tombala.Session
{
    /// <summary>Odadaki bir oyuncu. Botlar da burada listelenir.</summary>
    [Serializable]
    public class RoomMember
    {
        public string playerId = "";
        public string displayName = "";
        public bool isHost;
        public bool isBot;
        public bool isConnected = true;
        public bool isReady; // lobide kartını kopardı
        public int totalScore; // son oyundaki ellerin toplamı
    }

    /// <summary>Odanın son hali. Lobi ekranı sadece buna bakar.</summary>
    [Serializable]
    public class RoomState
    {
        public string localPlayerId = "";
        public bool isInMatch;
        public bool houseEventsEnabled = true;
        public int secondsPerHandful = 60;
        public int roundCount = 1;
        public int estimatedMinutes;
        public RoomMember[] members = new RoomMember[0];
    }

    /// <summary>Ağdan giden paketin türü. Değer, paketin ilk baytıdır; gerisi JSON'dur.</summary>
    public enum PacketKind : byte
    {
        Hello = 1,     // oyuncu -> host: HelloMessage
        Command = 2,   // oyuncu -> host: PlayerCommand
        Ready = 3,     // oyuncu -> host: ReadyMessage
        Room = 10,     // host -> oyuncu: RoomState
        Snapshot = 11, // host -> oyuncu: MatchSnapshot
        Event = 12,    // host -> oyuncu: MatchEvent
        Closed = 13    // host -> oyuncu: ClosedMessage
    }

    [Serializable]
    public class HelloMessage
    {
        /// <summary>Mesajların şekli değişince artır: eski sürümle gelen, garip hatalar yerine düzgün bir uyarı görür.</summary>
        public const int CurrentVersion = 11;

        public int version = CurrentVersion;
        public string displayName = "";
        public string joinKey = "";
    }

    [Serializable]
    public class ClosedMessage
    {
        public string reason = "";
    }

    [Serializable]
    public class ReadyMessage
    {
        public bool isReady;
    }
}
