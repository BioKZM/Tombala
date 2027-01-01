using System;
using Tombala.Rules;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Eldeki bir özel kart. Adı ve çizimi hazır görselin içindedir; kart yoksa yeri de görünmez.</summary>
    public sealed class PowerCardView
    {
        static readonly (PowerCardType card, string className)[] CardClasses =
        {
            (PowerCardType.Eraser, "card--eraser"), (PowerCardType.Fog, "card--fog"),
            (PowerCardType.Shield, "card--shield"), (PowerCardType.SleightOfHand, "card--sleight"), (PowerCardType.Joker, "card--joker")
        };

        public event Action Clicked;

        /// <summary>İmleç kartın üstüne geldi (true) ya da ayrıldı.</summary>
        public event Action<bool> Hovered;

        readonly Button root;

        public PowerCardView(Button root)
        {
            this.root = root;
            root.clicked += () => Clicked?.Invoke();
            root.RegisterCallback<PointerEnterEvent>(pointerEvent => Hovered?.Invoke(true));
            root.RegisterCallback<PointerLeaveEvent>(pointerEvent => Hovered?.Invoke(false));
        }

        public void Show(PowerCardType shownCard, bool isSelected)
        {
            foreach ((PowerCardType card, string className) in CardClasses) root.EnableInClassList(className, card == shownCard);
            root.EnableInClassList("power-card--selected", isSelected);
            root.style.display = shownCard == PowerCardType.None ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
