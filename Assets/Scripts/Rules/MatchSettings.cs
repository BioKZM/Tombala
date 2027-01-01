using System;

namespace Tombala.Rules
{
    [Serializable]
    public class MatchSettings
    {
        public const int MaxPlayers = 8;

        /// <summary>Kapalıysa klasik tombala: olay da özel kart da yoktur.</summary>
        public bool houseEventsEnabled = true;

        // Kağıt seçme
        public int ticketsOnTable = 8; // kişi az olsa da sekiz renk ortaya serilir, en az oyuncu sayısı kadar
        public float secondsToPickTicket = 20f;
        public float secondsAfterEveryonePicked = 1.5f;

        // Avuç
        public const int StonesPerHandful = 5;
        /// <summary>Dolu bir avucun süresi. Taşların arası bunun altıda biridir, son taştan sonra iki ara kadar daha beklenir: 60 sn = 5 taş x 10 sn + 10 sn.</summary>
        public float secondsPerHandful = 60f;
        /// <summary>Çekilen taşın kimsenin kartında olmayan bir sayı olma ihtimali. Her boş taş elde bir kez çıkar.</summary>
        public double blankStoneChance = 0.15;
        public float secondsBeforeFirstStone = 3f;
        public float secondsBetweenHandfuls = 2f; // el bohçaya girer, taşları karıştırır

        // Olaylar
        public int minUncleHandfuls = 2, maxUncleHandfuls = 3; // bir elde dayının çektiği avuç: ortalama iki buçuk
        public float shakeSeconds = 15f;
        public float shakeDropShare = 0.4f;         // masa sallanınca kartındaki taşların bu kadarı düşer
        public float fallenStoneSeconds = 10f;      // kedinin düşürdüğü taşı bulma süresi
        public float wrongReturnLockSeconds = 1f;   // düşen taşı yanlış yere koyunca
        public float greetingDurationShare = 0.5f;  // tebrikleşmede avuç bu oranda kısalır
        public float greetingLossShare = 0.3f;      // kimseyi tebrik etmeyenin kaybettiği taş oranı
        public int maxGreetingLoss = 4;
        public float secondsAfterEventStart = 2.5f; // olay başlayınca ilk taşa kadar nefes payı
        public float midnightCountdownSeconds = 10f;
        public float minEventTaskSeconds = 0.8f;    // kedi ve çayı bundan hızlı bitirdim diyen inandırıcı değil

        // Özel kartlar
        public int maxHandSize = 2;
        public int attackImmunityDraws = 5;
        public float sleightOfHandSeconds = 6f;

        /// <summary>Kedi, çay ve sallantıda kaç kişi kart kazanır: ilk ve hatasız bitiren yarısı.</summary>
        public int EventCardCount(int playerCount) => Math.Max(1, playerCount / 2);

        // Cezalar
        /// <summary>Yanlış taşa ya da sayıya basan ve boşuna bağıran, bir taşın çıkma süresi kadar bekler: 60 sn'lik turda 10, 30'lukta 5 sn.</summary>
        public float MistakeLockSeconds => secondsPerHandful / (StonesPerHandful + 1);

        /// <summary>Bohça boşaldı ama kimse tombala demedi: bu kadar beklenir, sonra el berabere biter.</summary>
        public float secondsAfterLastDraw = 20f;
    }
}
