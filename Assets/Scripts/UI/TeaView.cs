using System;
using Tombala.Audio;
using Tombala.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>
    /// Kartın üstüne konan çay. Tutulup yavaşça kartın dışına çekilir. Hızlanınca bardak sallanır, daha da hızlanırsa dökülür; altındaki sayılar olay bitene kadar bulanır.
    /// </summary>
    public sealed class TeaView
    {
        const float SpillPixelsPerSecond = 750f, WobblePixelsPerSecond = 400f;
        const float SpeedSmoothing = 0.35f; // tek bir titreme çayı dökmesin
        static readonly Vector2[] Places = { new Vector2(530, 564), new Vector2(870, 564), new Vector2(1210, 564) };
        static readonly Rect TicketArea = new Rect(420, 440, 1160, 492), GridArea = new Rect(469, 513, 1062, 370);
        const int SpillColumns = 3, SpillRows = 2; // kağıt üstünde kaç kutu ıslanır

        /// <summary>Bardak karttan kalktı. Değer: dökülmediyse true.</summary>
        public event Action<bool> Removed;

        /// <summary>Çay döküldü: ıslanan ilk sütun, ilk satır, sütun ve satır sayısı.</summary>
        public event Action<int, int, int, int> Spilled;

        const float StirVolume = 0.6f;
        readonly VisualElement root, spill;
        readonly GameSounds sounds;
        readonly HandHintView hint;
        Vector2 position, lastPointerPosition;
        float speed;
        long lastMoveTime;
        bool isOnTicket, isDragging;

        public TeaView(VisualElement root, VisualElement spill, GameSounds sounds)
        {
            this.root = root;
            this.sounds = sounds;
            this.spill = spill;
            hint = new HandHintView(root.Q("TeaHint"));
            root.RegisterCallback<PointerDownEvent>(OnPointerDown);
            root.RegisterCallback<PointerMoveEvent>(OnPointerMoved);
            root.RegisterCallback<PointerUpEvent>(pointerEvent => StopDragging(pointerEvent.pointerId));
            root.RegisterCallback<PointerCaptureOutEvent>(pointerEvent => isDragging = false);
            SetGone(true);
        }

        public void Arrive()
        {
            MoveTo(Places[UnityEngine.Random.Range(0, Places.Length)]);
            isOnTicket = true;
            spill.RemoveFromClassList("tea-spill--visible");
            SetGone(false);
            hint.SetVisible(true);
            sounds.Play(SoundNames.TeaArrive);
            sounds.StartLoop(SoundNames.TeaStir, StirVolume);
        }

        /// <summary>Olay bitince hem bardak hem leke kalkar.</summary>
        public void GoAway()
        {
            isOnTicket = false;
            sounds.StopLoop(SoundNames.TeaStir);
            spill.RemoveFromClassList("tea-spill--visible");
            SetGone(true);
        }

        void OnPointerDown(PointerDownEvent pointerEvent)
        {
            if (!isOnTicket) return;
            isDragging = true;
            hint.SetVisible(false);
            sounds.StopLoop(SoundNames.TeaStir); // bardağı tutunca kaşık durur
            sounds.Play(SoundNames.TeaSlide);
            speed = 0f;
            lastPointerPosition = ToStage(pointerEvent.position);
            lastMoveTime = pointerEvent.timestamp;
            root.CapturePointer(pointerEvent.pointerId);
        }

        void OnPointerMoved(PointerMoveEvent pointerEvent)
        {
            if (!isDragging || !isOnTicket) return;
            Vector2 pointerPosition = ToStage(pointerEvent.position);
            Vector2 movement = pointerPosition - lastPointerPosition;
            float seconds = Mathf.Max(0.004f, (pointerEvent.timestamp - lastMoveTime) / 1000f);
            lastPointerPosition = pointerPosition;
            lastMoveTime = pointerEvent.timestamp;
            speed = Mathf.Lerp(speed, movement.magnitude / seconds, SpeedSmoothing);
            MoveTo(position + movement);
            root.EnableInClassList("tea--wobble", speed > WobblePixelsPerSecond);

            Vector2 center = position + new Vector2(root.layout.width, root.layout.height) / 2f;
            if (speed > SpillPixelsPerSecond) Finish(pointerEvent.pointerId, center, false);
            else if (!TicketArea.Contains(center)) Finish(pointerEvent.pointerId, center, true);
        }

        void Finish(int pointerId, Vector2 center, bool isClean)
        {
            isOnTicket = false;
            StopDragging(pointerId);
            sounds.Play(isClean ? SoundNames.TeaArrive : SoundNames.TeaSpill);
            SetGone(true);
            if (!isClean)
            {
                float cellWidth = GridArea.width / TombalaTicket.ColumnCount, cellHeight = GridArea.height / TombalaTicket.RowCount;
                int column = Mathf.Clamp(Mathf.RoundToInt((center.x - GridArea.x) / cellWidth - SpillColumns / 2f), 0, TombalaTicket.ColumnCount - SpillColumns);
                int row = Mathf.Clamp(Mathf.RoundToInt((center.y - GridArea.y) / cellHeight - SpillRows / 2f), 0, TombalaTicket.RowCount - SpillRows);
                spill.style.left = GridArea.x - TicketArea.x + (column + SpillColumns / 2f) * cellWidth - spill.layout.width / 2f;
                spill.style.top = GridArea.y - TicketArea.y + (row + SpillRows / 2f) * cellHeight - spill.layout.height / 2f;
                Spilled?.Invoke(column, row, SpillColumns, SpillRows);
                spill.AddToClassList("tea-spill--visible");
            }
            Removed?.Invoke(isClean);
        }

        void StopDragging(int pointerId)
        {
            isDragging = false;
            root.RemoveFromClassList("tea--wobble");
            if (isOnTicket) hint.SetVisible(true); // yarıda bıraktı
            if (root.HasPointerCapture(pointerId)) root.ReleasePointer(pointerId);
        }

        void MoveTo(Vector2 newPosition)
        {
            position = newPosition;
            root.style.left = position.x;
            root.style.top = position.y;
        }

        void SetGone(bool isGone)
        {
            root.EnableInClassList("tea--gone", isGone);
            if (isGone) hint.SetVisible(false);
            root.pickingMode = isGone ? PickingMode.Ignore : PickingMode.Position;
        }

        Vector2 ToStage(Vector3 panelPosition) => root.parent.WorldToLocal((Vector2)panelPosition);
    }
}
