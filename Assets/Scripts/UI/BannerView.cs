using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Ortaya damga gibi inen büyük yazı: çinko, rezil olan, saldırı, yeni yıl. Hareketi USS'te (.banner / .banner--in).</summary>
    public sealed class BannerView
    {
        public const string Good = "banner--good", Bad = "banner--bad", Attack = "banner--attack";
        const long VisibleMilliseconds = 2200;
        static readonly string[] ToneClasses = { Good, Bad, Attack };

        readonly VisualElement root;
        readonly Label label;
        readonly IVisualElementScheduledItem hide;

        public BannerView(VisualElement root)
        {
            this.root = root;
            label = root.Q<Label>();
            hide = root.schedule.Execute(Hide);
            hide.Pause();
        }

        public void Show(string text, string toneClass)
        {
            label.text = text;
            foreach (string candidateClass in ToneClasses) root.EnableInClassList(candidateClass, candidateClass == toneClass);
            root.AddToClassList("banner--in");
            hide.ExecuteLater(VisibleMilliseconds);
        }

        public void Hide() => root.RemoveFromClassList("banner--in");
    }
}
