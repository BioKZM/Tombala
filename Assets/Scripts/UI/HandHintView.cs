using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Kedi ve çayın üstünde ne yapılacağını gösteren el: iki nokta arasında gidip gelir, yanında kısa bir yazı durur.</summary>
    public sealed class HandHintView
    {
        const long StrokeMilliseconds = 800;
        const string HiddenClass = "hint--hidden", MovedClass = "hint__hand--moved";

        readonly VisualElement root, hand;

        public HandHintView(VisualElement root)
        {
            this.root = root;
            hand = root.Q(className: "hint__hand");
            root.schedule.Execute(() => hand.ToggleInClassList(MovedClass)).Every(StrokeMilliseconds);
            SetVisible(false);
        }

        public void SetVisible(bool isVisible) => root.EnableInClassList(HiddenClass, !isVisible);
    }
}
