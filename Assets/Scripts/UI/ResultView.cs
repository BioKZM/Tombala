using System;
using Tombala.Rules;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>El sonu: defter sayfasında sıralama. Puanlar bu oyunun bütün ellerinin toplamıdır, son elden sonra kazanan ilan edilir.</summary>
    public sealed class ResultView
    {
        readonly VisualElement root;
        readonly Label title, subtitle, nextRoundLabel, playAgainLabel;
        readonly VisualElement[] rows = new VisualElement[MatchSettings.MaxPlayers];
        readonly StatusIconsView[] icons = new StatusIconsView[MatchSettings.MaxPlayers];

        public ResultView(VisualElement root)
        {
            this.root = root;
            title = root.Q<Label>("ResultTitle");
            subtitle = root.Q<Label>("ResultSubtitle");
            nextRoundLabel = root.Q<Label>("NextRoundLabel");
            playAgainLabel = root.Q("PlayAgainButton").Q<Label>();
            for (int index = 0; index < rows.Length; index++)
            {
                rows[index] = root.Q("ResultRow" + index);
                icons[index] = new StatusIconsView(rows[index]);
            }
        }

        public void Hide() => root.style.display = DisplayStyle.None;

        public void Show(MatchSnapshot snapshot)
        {
            root.style.display = DisplayStyle.Flex;
            var ranking = (PlayerSummary[])snapshot.players.Clone();
            Array.Sort(ranking, (first, second) => second.score != first.score ? second.score - first.score : second.markedCount - first.markedCount);
            title.text = snapshot.IsLastRound ? GameWinnerText(ranking, snapshot) : RoundWinnerText(snapshot);
            subtitle.text = snapshot.IsLastRound ? LastRoundText(snapshot) : "";
            playAgainLabel.text = snapshot.IsLastRound ? "YENİ OYUN" : "SIRADAKİ EL";
            nextRoundLabel.text = snapshot.IsLastRound ? "" : (snapshot.roundNumber + 1) + ". el " + (int)Math.Ceiling(snapshot.secondsToNextRound) + " saniye sonra";
            for (int index = 0; index < rows.Length; index++)
            {
                VisualElement row = rows[index];
                row.style.display = index < ranking.Length ? DisplayStyle.Flex : DisplayStyle.None;
                if (index >= ranking.Length) continue;
                PlayerSummary player = ranking[index];
                row.Q<Label>("ResultName").text = player.displayName;
                icons[index].Show(player, snapshot);
                row.Q<Label>("ResultMarked").text = player.markedCount + "/" + TombalaTicket.NumberCount;
                row.Q<Label>("ResultScore").text = player.score + " puan";
                row.Q<Label>("ResultGain").text = snapshot.roundCount > 1 ? "+" + player.roundScore : "";
                row.EnableInClassList("result__row--me", player.playerId == snapshot.localPlayerId);
            }
        }

        static string RoundWinnerText(MatchSnapshot snapshot)
        {
            if (snapshot.winnerPlayerId == "") return "Kimse tombala demedi";
            if (snapshot.winnerPlayerId == snapshot.localPlayerId) return "Tombala! Bu el senin";
            return "Tombala: " + GameTexts.NameOf(snapshot.winnerPlayerId, snapshot);
        }

        /// <summary>Oyunu kazananla son eli bitiren farklı kişiler olabilir, karışmasın.</summary>
        static string LastRoundText(MatchSnapshot snapshot) => snapshot.winnerPlayerId == ""
            ? "Son elde kimse tombala demedi"
            : "Son elin tombalası: " + GameTexts.NameOf(snapshot.winnerPlayerId, snapshot);

        static string GameWinnerText(PlayerSummary[] ranking, MatchSnapshot snapshot)
        {
            PlayerSummary[] winners = Array.FindAll(ranking, player => player.score == ranking[0].score);
            if (winners.Length > 1) return "Oyun bitti: berabere!";
            return winners[0].playerId == snapshot.localPlayerId ? "Oyunu kazandın!" : "Oyunu kazanan: " + winners[0].displayName;
        }
    }
}
