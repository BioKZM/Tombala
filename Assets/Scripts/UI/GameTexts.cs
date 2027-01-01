using System;
using Tombala.Rules;

namespace Tombala.UI
{
    /// <summary>Oyuncunun gördüğü adlar ve cümleler tek yerde dursun: kartlar, olaylar, çinkolar.</summary>
    public static class GameTexts
    {
        public static string CardName(PowerCardType card)
        {
            switch (card)
            {
                case PowerCardType.Eraser: return "Silgi";
                case PowerCardType.Fog: return "Sis";
                case PowerCardType.Shield: return "Kalkan";
                case PowerCardType.SleightOfHand: return "El Çabukluğu";
                case PowerCardType.Joker: return "Joker";
                default: return "";
            }
        }

        /// <summary>İmleç kartın üstüne gelince okunur.</summary>
        public static string CardDescription(PowerCardType card)
        {
            switch (card)
            {
                case PowerCardType.Eraser: return "Seçtiğin rakibin bir taşı bohçaya döner";
                case PowerCardType.Fog: return "Seçtiğin rakip bu tur kartını zor görür";
                case PowerCardType.Shield: return "Sana gelen ilk saldırıyı durdurur";
                case PowerCardType.SleightOfHand: return "İki taştan birini sonraki avuca sen koyarsın";
                case PowerCardType.Joker: return "Bir sayını bedava kapatırsın, son sayı olmaz";
                default: return "";
            }
        }

        /// <summary>Haber kağıdındaki yazı. Bu avuç bitince olacak.</summary>
        public static string EventAnnouncement(HouseEventType houseEvent)
        {
            switch (houseEvent)
            {
                case HouseEventType.TableShake: return "MASA SALLANACAK";
                case HouseEventType.PowerCut: return "IŞIKLAR GİDECEK";
                case HouseEventType.Cat: return "KEDİ GELİYOR";
                case HouseEventType.Tea: return "ÇAY GELİYOR";
                case HouseEventType.UncleDraws: return "DAYI ÇEKECEK";
                case HouseEventType.Greeting: return "TEBRİKLEŞME VAR";
                default: return "";
            }
        }

        public static string EventReward(MatchEvent matchEvent)
        {
            if (matchEvent.card == PowerCardType.None) return "Elin dolu, 1 puan aldın";
            string cardName = CardName(matchEvent.card);
            return matchEvent.houseEvent == HouseEventType.Greeting ? "Hediyen var: " + cardName : cardName + " kartını kazandın";
        }

        public static string EventLoss(EventLossReason reason)
        {
            switch (reason)
            {
                case EventLossReason.Mistake: return "Hata yaptın, kart yok";
                case EventLossReason.Fogged: return "Sisteyken kart kazanılmaz";
                default: return "Geç kaldın, kartlar bitti";
            }
        }

        public static string ClaimName(ClaimType claim)
        {
            switch (claim)
            {
                case ClaimType.FirstCinko: return "1. çinko";
                case ClaimType.SecondCinko: return "2. çinko";
                case ClaimType.Tombala: return "tombala";
                default: return "";
            }
        }

        public static string NameOf(string playerId, MatchSnapshot snapshot)
        {
            if (string.IsNullOrEmpty(playerId)) return "";
            if (playerId == snapshot.localPlayerId) return "Sen";
            PlayerSummary player = Array.Find(snapshot.players, candidate => candidate.playerId == playerId);
            return player == null ? "?" : player.displayName;
        }
    }
}
