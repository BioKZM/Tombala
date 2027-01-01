using System;

namespace Tombala.Rules
{
    // Oyuncu -> host: PlayerCommand. Host -> oyuncu: MatchSnapshot (son durum) ve MatchEvent (az önce ne oldu).
    // Hepsi JsonUtility ile yazılıp okunabilsin diye sade alanlardan oluşur.

    /// <summary>
    /// PickingTickets: kağıtlar ortada, herkes birini seçiyor. EventPause: çekiliş durdu, sallantı toparlanıyor ya da yeni yıla geri sayılıyor.
    /// </summary>
    public enum MatchPhase { Drawing = 0, EventPause = 1, Finished = 2, PickingTickets = 3 }
    public enum ClaimType { None = 0, FirstCinko = 1, SecondCinko = 2, Tombala = 3 }

    public enum CommandType
    {
        MarkNumber = 0,        // number
        ClaimCinko = 1,
        ClaimTombala = 2,
        PlayCard = 3,          // cardIndex + (targetPlayerId ya da number)
        ChooseDrawNumber = 4,  // number (El Çabukluğu)
        ReadyToPlay = 6,       // kuralları okudum, el başlayabilir (odayı kuran sayar, hakeme gitmez)
        PickTicket = 7,        // number: ortadaki kağıdın sırası
        GreetPlayer = 8,       // targetPlayerId (tebrikleşme)
        FinishEventTask = 5    // number: 1 temiz bitti, 0 ceza yedi (kedi kızdı, çay döküldü)
    }

    [Serializable]
    public class PlayerCommand
    {
        public CommandType type;
        public int number;
        public int cardIndex;
        public string targetPlayerId = "";
    }

    public enum MatchEventType
    {
        NumberDrawn = 0,     // number (dayı çekerken 0, sayı bilmecede saklı)
        ClaimAccepted = 1,   // playerId, claim
        ClaimFalse = 2,      // playerId, claim
        ClaimLate = 3,       // playerId (sadece o oyuncuya gider)
        CardPlayed = 4,      // playerId, card, targetPlayerId
        AttackBlocked = 5,   // playerId, card, targetPlayerId
        StoneLost = 6,       // targetPlayerId, number; playerId: Silgi'yi oynayan, kedinin düşürdüğü bulunamadıysa boş (sadece hedefe gider)
        WrongMark = 7,       // playerId, number (sadece o oyuncuya gider)
        EventAnnounced = 8,  // houseEvent
        EventStarted = 9,    // houseEvent
        EventWon = 10,       // playerId, houseEvent, card (eli doluysa None: kart yerine 1 puan)
        EventEnded = 11,     // houseEvent
        MatchFinished = 12,  // playerId (berabere bittiyse boş)
        StoneMissed = 13,    // number (sadece taşı kaçıran oyuncuya gider)
        HandfulCleared = 14, // number: bohçaya dönen taş sayısı
        HandfulDrawn = 15,   // el bohçadan çıktı, taşlar sırayla okunacak
        EventLost = 16,      // number: EventLossReason (sadece o oyuncuya gider)
        StoneFell = 17,      // kızgın kedi bir taşını düşürdü (sadece o oyuncuya gider)
        GreetingMissed = 18, // number: tebrik etmediği için kaybettiği taş sayısı (sadece o oyuncuya gider)
        PlayerGreeted = 19   // playerId, targetPlayerId (sadece hedefe gider)
    }

    /// <summary>Olayı bitiren oyuncu neden kart alamadı?</summary>
    public enum EventLossReason { None = 0, TooLate = 1, Mistake = 2, Fogged = 3 }

    [Serializable]
    public class MatchEvent
    {
        public MatchEventType type;
        public string playerId = "";
        public string targetPlayerId = "";
        public int number;
        public PowerCardType card;
        public ClaimType claim;
        public HouseEventType houseEvent;
    }

    /// <summary>El başında ortaya dağıtılan kağıt.</summary>
    [Serializable]
    public class TableTicket
    {
        public int[] cells = new int[0];
        public int color;
        public string ownerPlayerId = ""; // boşsa daha kimse almadı
    }

    /// <summary>Bir oyuncunun gördüğü oyun. Rakiplerin kartları masada açıktır, ellerindeki özel kartlar gizlidir.</summary>
    [Serializable]
    public class MatchSnapshot
    {
        public MatchPhase phase;
        public bool houseEventsEnabled;
        public int[] openStones = new int[0];    // bu avuçtan okunan taşlar, en yenisi sonda; bilmecesi daha açıklanmamış olan 0
        public string[] riddles = new string[0]; // openStones ile aynı sırada: dayının o taş için dediği, yoksa boş
        public bool areAllStonesOpen;            // avuçta okunmamış taş kalmadı
        public int remainingNumberCount;
        public float secondsToNextStep;          // avucun ya da duraklamanın bitişi
        public float secondsOfStep;
        public string firstCinkoPlayerId = "";
        public string secondCinkoPlayerId = "";
        public string winnerPlayerId = "";

        public HouseEventType announcedEvent;
        public HouseEventType activeEvent;
        public bool isLocalEventTaskDone;
        public int scatteredStoneCount;          // düşen, geri konmamış taşların
        public float fallenSeconds;              // kedinin düşürdüğü taşı bulmak için kalan süre
        public bool isScoreDoubled;

        public TableTicket[] tableTickets = new TableTicket[0]; // sadece kağıt seçilirken dolu

        // Lobiden geçerken el, herkes kuralları okuyup bir tuşa basınca başlar
        public int readingPlayerCount;
        public bool isLocalPlayerReading;

        // Bir oyun birkaç elden oluşur, puanlar birikir (odayı kuran sayar)
        public int roundNumber = 1;
        public int roundCount = 1;
        public float secondsToNextRound;
        public float secondsPlayed;              // oyun başlayalı geçen süre, bütün eller
        public bool IsLastRound => roundNumber >= roundCount;

        public string localPlayerId = "";
        public int[] ticketCells = new int[0];
        public bool[] markedCells = new bool[0];
        public PowerCardType[] hand = new PowerCardType[0];
        public int[] drawChoices = new int[0];
        public float lockSeconds;
        public int[] lostOpenNumbers = new int[0]; // masada açık ama kaybettiğin için bu avuçta geri alamadığın taşlar

        public PlayerSummary[] players = new PlayerSummary[0];
    }

    /// <summary>Herkesin herkes hakkında görebildiği bilgiler.</summary>
    [Serializable]
    public class PlayerSummary
    {
        public string playerId = "";
        public string displayName = "";
        public int markedCount;
        public int handCount;
        public int score;
        public int roundScore; // toplam puanın bu elde gelen kısmı
        public bool hasShield;
        public bool isFogged;
        public int immuneDrawsLeft;

        /// <summary>Tebrikleşmede bu durumu gören oyuncu onu tebrik etti mi?</summary>
        public bool isGreeted;

        public int ticketColor;
        public int[] ticketCells = new int[0];
        /// <summary>Kapalı kutular: 5. bit açıksa 5. kutuda taş var. Ağdan az yer tutsun diye tek sayıdır.</summary>
        public int markedCellBits;

        public bool IsMarked(int cell) => (markedCellBits & 1 << cell) != 0;
    }
}
