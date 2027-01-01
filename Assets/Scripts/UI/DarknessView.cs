using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Elektrik kesintisi: ortası delik kocaman siyah bir perde imleci takip eder, mum ışığı gibi sadece çevresi görünür.</summary>
    public sealed class DarknessView
    {
        static readonly Vector2 CurtainSize = new Vector2(5760f, 3240f); // USS'teki .darkness ile aynı

        readonly VisualElement curtain, stage;
        Vector2 candlePosition = new Vector2(960f, 540f);

        public DarknessView(VisualElement curtain, VisualElement stage)
        {
            this.curtain = curtain;
            this.stage = stage;
            stage.panel?.visualTree.RegisterCallback<PointerMoveEvent>(OnPointerMoved, TrickleDown.TrickleDown);
            stage.RegisterCallback<PointerMoveEvent>(OnPointerMoved, TrickleDown.TrickleDown);
            MoveCurtain();
        }

        public void SetOn(bool isOn) => curtain.EnableInClassList("darkness--on", isOn);

        void OnPointerMoved(PointerMoveEvent pointerEvent)
        {
            candlePosition = stage.WorldToLocal((Vector2)pointerEvent.position);
            MoveCurtain();
        }

        void MoveCurtain()
        {
            curtain.style.left = candlePosition.x - CurtainSize.x / 2f;
            curtain.style.top = candlePosition.y - CurtainSize.y / 2f;
        }
    }
}
