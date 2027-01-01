using Tombala.Rules;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Bir oyuncunun durumunu yazı yerine simgeyle gösterir: sis, kalkan, 1. ve 2. çinko.</summary>
    public sealed class StatusIconsView
    {
        const string VisibleClass = "icon--on";

        readonly VisualElement fog, shield, firstCinko, secondCinko;

        /// <param name="root">İçinde simgeler olan herhangi bir öğe.</param>
        public StatusIconsView(VisualElement root)
        {
            fog = root.Q(className: "icon--fog");
            shield = root.Q(className: "icon--shield");
            firstCinko = root.Q(className: "icon--cinko1");
            secondCinko = root.Q(className: "icon--cinko2");
        }

        public void Show(PlayerSummary player, MatchSnapshot snapshot)
        {
            fog.EnableInClassList(VisibleClass, player.isFogged);
            shield.EnableInClassList(VisibleClass, player.hasShield);
            firstCinko.EnableInClassList(VisibleClass, player.playerId == snapshot.firstCinkoPlayerId);
            secondCinko.EnableInClassList(VisibleClass, player.playerId == snapshot.secondCinkoPlayerId);
        }
    }
}
