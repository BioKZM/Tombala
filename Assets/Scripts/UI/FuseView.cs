using Tombala.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Avucun süresi: kartın üstünde duran kağıt şerit soldan sağa yanar. Üç kağıt kare kalan süreyi gösterir: 30, 15, 0.</summary>
    public sealed class FuseView
    {
        const long FrameMilliseconds = 33, FlickerMilliseconds = 110;
        const float StripWidth = 640f, StripOverflow = 24f;
        const int MarkCount = 3, FlameCount = 3;

        readonly VisualElement strip, flame;
        readonly VisualElement[] marks = new VisualElement[MarkCount];
        readonly Label[] markLabels = new Label[MarkCount];
        float secondsLeft, secondsTotal, lastFrameTime;
        int flameIndex;
        bool isBurning;

        public FuseView(VisualElement root)
        {
            strip = root.Q("FuseStrip");
            flame = root.Q("Flame");
            for (int index = 0; index < MarkCount; index++)
            {
                marks[index] = root.Q("FuseMark" + index);
                markLabels[index] = marks[index].Q<Label>();
            }
            root.schedule.Execute(Burn).Every(FrameMilliseconds);
            root.schedule.Execute(Flicker).Every(FlickerMilliseconds);
            PutOut();
        }

        public void Show(MatchSnapshot snapshot)
        {
            if (snapshot.openStones.Length == 0) { PutOut(); return; }
            secondsLeft = snapshot.secondsToNextStep;
            secondsTotal = Mathf.Max(0.1f, snapshot.secondsOfStep);
            for (int index = 0; index < MarkCount; index++)
                markLabels[index].text = Mathf.RoundToInt(secondsTotal * (MarkCount - 1 - index) / (MarkCount - 1)).ToString();
            isBurning = true;
            flame.RemoveFromClassList("flame--out");
            Redraw();
        }

        /// <summary>Yeni şerit gelir, alev söner.</summary>
        public void PutOut()
        {
            isBurning = false;
            flame.AddToClassList("flame--out");
            strip.style.left = -StripOverflow;
            foreach (VisualElement mark in marks) mark.RemoveFromClassList("fuse-mark--burnt");
        }

        /// <summary>Durum paketleri arasında da akıcı yansın diye süreyi kendi de sayar.</summary>
        void Burn()
        {
            float now = Time.unscaledTime;
            float elapsedSeconds = now - lastFrameTime;
            lastFrameTime = now;
            if (!isBurning) return;
            secondsLeft = Mathf.Max(0f, secondsLeft - elapsedSeconds);
            Redraw();
        }

        void Redraw()
        {
            float burntShare = 1f - Mathf.Clamp01(secondsLeft / secondsTotal);
            float burntWidth = burntShare * StripWidth;
            strip.style.left = burntWidth;
            flame.style.left = burntWidth;
            for (int index = 0; index < MarkCount; index++)
                marks[index].EnableInClassList("fuse-mark--burnt", burntShare >= (float)index / (MarkCount - 1) && burntShare > 0.02f);
        }

        void Flicker()
        {
            if (!isBurning) return;
            flame.RemoveFromClassList("flame--" + flameIndex);
            flameIndex = (flameIndex + 1) % FlameCount;
            flame.AddToClassList("flame--" + flameIndex);
        }
    }
}
