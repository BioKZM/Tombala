namespace Tombala.Rules
{
    /// <summary>
    /// Evin başına gelen, herkesi birden etkileyen olaylar. Bir avuç önceden haber verilir.
    /// Değerler ağdan sayı olarak gider: sıralarını değiştirme, yenisini sona ekle.
    /// </summary>
    public enum HouseEventType
    {
        None = 0,
        TableShake = 1,   // Masa sallanır: herkesin taşlarının bir kısmı düşer, yerleri hatırlanıp geri konur
        PowerCut = 2,     // Elektrik kesilir: ekran karanlık, imleç mum ışığı
        Cat = 3,          // Kedi kartın üstüne yatar: okşamadan taş alınmaz, kızarsa bir taş düşürür
        Tea = 4,          // Çay bardağı kartın üstüne konur: çekmeden taş alınmaz, dökülürse sayılar bulanır
        UncleDraws = 5,   // Taşı dayı çeker: sayıyı düz söylemez
        Midnight = 6,     // Yılbaşı gece yarısı: geri sayım, sonra elin puanı ikiye katlanır
        Greeting = 7      // Tebrikleşme: avuç yarı sürede biter, herkes herkesin kartına basar
    }
}
