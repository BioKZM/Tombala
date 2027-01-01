namespace Tombala.Rules
{
    /// <summary>Oyundaki özel kartlar. Değerler ağdan sayı olarak gider: sıralarını değiştirme, yenisini sona ekle. (3 boş: Makara oyundan çıktı.)</summary>
    public enum PowerCardType
    {
        None = 0,
        Eraser = 1,        // Silgi
        Fog = 2,           // Sis
        Shield = 4,        // Kalkan
        SleightOfHand = 5, // El Çabukluğu
        Joker = 6
    }

    public static class PowerCards
    {
        public static readonly PowerCardType[] All =
        {
            PowerCardType.Eraser, PowerCardType.Fog, PowerCardType.Shield,
            PowerCardType.SleightOfHand, PowerCardType.Joker
        };

        /// <summary>Kart dağıtılırken gelme ağırlığı: Kalkan ve Sis öbürlerinin yarısından az gelir.</summary>
        public static int DealWeight(PowerCardType card) => card == PowerCardType.Shield || card == PowerCardType.Fog ? 2 : 5;

        /// <summary>Oynamak için bir rakip seçmek gerekiyor mu?</summary>
        public static bool NeedsTarget(PowerCardType card) => card == PowerCardType.Eraser || card == PowerCardType.Fog;

        /// <summary>Oynamak için kendi kartından bir sayı seçmek gerekiyor mu?</summary>
        public static bool NeedsOwnNumber(PowerCardType card) => card == PowerCardType.Joker;
    }
}
