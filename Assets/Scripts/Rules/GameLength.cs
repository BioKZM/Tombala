using System;

namespace Tombala.Rules
{
    /// <summary>Oyunun kaç el süreceği. Kişi sayısına göre hedeflenen süreye en yakın el sayısı seçilir: iki kişi kısa, sekiz kişi uzun oynar.</summary>
    public static class GameLength
    {
        public const int MaxRounds = 8;
        const float SecondsBetweenRounds = 12f, SecondsToPickTickets = 15f;

        /// <summary>Oyuncu sayısına göre, botlu denemelerde bir elin sürdüğü ortalama avuç. İlk iki sıra boş.</summary>
        static readonly float[] HandfulsPerRound = { 0f, 0f, 6.7f, 8.6f, 10.5f, 11.7f, 12.7f, 13.6f, 14.3f };
        /// <summary>Hedeflenen oyun süresi (dakika), oyuncu sayısına göre.</summary>
        static readonly float[] TargetMinutes = { 0f, 0f, 12f, 14f, 17f, 19f, 21f, 23f, 25f };

        public static int RoundsFor(int playerCount, int secondsPerHandful)
        {
            int rounds = (int)Math.Round(TargetMinutes[Clamp(playerCount)] / Math.Max(1f, MinutesPerRound(playerCount, secondsPerHandful)));
            return Math.Max(1, Math.Min(MaxRounds, rounds));
        }

        public static int EstimateMinutes(int playerCount, int roundCount, int secondsPerHandful) =>
            (int)Math.Round(MinutesPerRound(playerCount, secondsPerHandful) * roundCount + SecondsBetweenRounds / 60f * (roundCount - 1));

        static float MinutesPerRound(int playerCount, int secondsPerHandful) =>
            (HandfulsPerRound[Clamp(playerCount)] * secondsPerHandful + SecondsToPickTickets) / 60f;

        static int Clamp(int playerCount) => Math.Max(0, Math.Min(MatchSettings.MaxPlayers, playerCount));
    }
}
