using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>Host'un bir oyuncu hakkında bildiği her şey.</summary>
    public sealed class MatchPlayer
    {
        public readonly string PlayerId;
        public readonly string DisplayName;
        /// <summary>Ortadan seçtiği kağıt. Seçene kadar boştur.</summary>
        public TombalaTicket Ticket { get; set; } = TombalaTicket.Empty;
        public readonly HashSet<int> MarkedNumbers = new HashSet<int>();

        /// <summary>Masa sallanınca ya da kızgın kedi giderken düşen, henüz geri konmamış taşlar.</summary>
        public readonly HashSet<int> ScatteredNumbers = new HashSet<int>();

        /// <summary>Masada açıkken kaybettiği taşlar (Silgi, bulunamayan taş). O avuçta geri alamaz, bohçadan yeniden çıkmasını bekler.</summary>
        public readonly HashSet<int> LostOpenNumbers = new HashSet<int>();

        /// <summary>Kedinin düşürdüğü taşı bulmak için kalan süre. Avucun süresinden ayrıdır.</summary>
        public float FallenSecondsLeft;

        /// <summary>Tebrikleşmede kartına bastığı oyuncular.</summary>
        public readonly HashSet<string> GreetedPlayerIds = new HashSet<string>();

        public readonly List<PowerCardType> Hand = new List<PowerCardType>();

        /// <summary>El Çabukluğu oynandıysa seçmesi beklenen iki sayı, yoksa boş.</summary>
        public readonly List<int> DrawChoices = new List<int>();
        public float DrawChoiceSecondsLeft;
        public float LockSecondsLeft;
        public bool HasShield;
        /// <summary>Kartını zor görür. Avuç kalkınca kendiliğinden geçer.</summary>
        public bool IsFogged;
        public int ImmuneDrawsLeft;

        /// <summary>Süren olayda kendi işini bitirdi mi, bu sırada hata yaptı mı?</summary>
        public bool IsEventTaskDone;
        public bool HasEventMistake;

        /// <summary>Önceki ellerden gelen puan ve bu elde toplanan. Gece yarısı sadece bu elinki katlanır.</summary>
        public int StartingScore;
        public int RoundScore;
        public int RoundScoreMultiplier = 1;
        public int Score => StartingScore + RoundScore * RoundScoreMultiplier;

        public MatchPlayer(string playerId, string displayName)
        {
            PlayerId = playerId;
            DisplayName = displayName;
        }

        /// <summary>Yerine bot oynuyor: kağıt kapmaz, insanlar seçtikten sonra kalanlardan alır.</summary>
        public bool IsPlayedByBot { get; set; }

        public bool HasTicket => Ticket != TombalaTicket.Empty;
        public bool IsLocked => LockSecondsLeft > 0f;
        /// <summary>Bu sayı kartında var ama henüz kapatmadı mı?</summary>
        public bool Needs(int number) => Ticket.Contains(number) && !MarkedNumbers.Contains(number);

        /// <summary>Masada açık duran bu taşı şu an alabilir mi?</summary>
        public bool CanTake(int openNumber) => Needs(openNumber) && !LostOpenNumbers.Contains(openNumber);

        /// <summary>Kartın bir satırında kapalı kaç sayı var?</summary>
        public int CountMarkedInRow(int row)
        {
            int count = 0;
            for (int column = 0; column < TombalaTicket.ColumnCount; column++)
                if (MarkedNumbers.Contains(Ticket.Cells[row * TombalaTicket.ColumnCount + column])) count++;
            return count;
        }

        public bool HasFullTicket => MarkedNumbers.Count == TombalaTicket.NumberCount;

        public int CompletedRowCount
        {
            get
            {
                int completedRows = 0;
                for (int row = 0; row < TombalaTicket.RowCount; row++)
                    if (CountMarkedInRow(row) == TombalaTicket.NumbersPerRow) completedRows++;
                return completedRows;
            }
        }
    }
}
