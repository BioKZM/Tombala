using System;
using Tombala.Rules;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Soldan seçilen rakibin kartı ekranın ortasında büyük durur, taş koydukça güncellenir. Herhangi bir yere basınca kapanır.</summary>
    public sealed class RivalPreviewView
    {
        const long SlideInDelayMilliseconds = 20;

        public event Action Closed;

        readonly VisualElement overlay, paper;
        readonly TicketView ticket;
        readonly Label nameLabel, scoreLabel;
        readonly StatusIconsView icons;
        string playerId = "";

        public RivalPreviewView(VisualElement overlay)
        {
            this.overlay = overlay;
            paper = overlay.Q("PreviewTicket");
            nameLabel = overlay.Q<Label>("PreviewName");
            scoreLabel = overlay.Q<Label>("PreviewScore");
            icons = new StatusIconsView(overlay.Q("PreviewState"));
            ticket = new TicketView(paper);
            paper.Query<Button>().ForEach(cell => cell.pickingMode = PickingMode.Ignore); // sadece bakılır
            overlay.RegisterCallback<ClickEvent>(clickEvent => Closed?.Invoke());
        }

        public bool IsOpen => playerId != "";

        public void Open(string rivalPlayerId, MatchSnapshot snapshot)
        {
            playerId = rivalPlayerId;
            overlay.style.display = DisplayStyle.Flex;
            overlay.schedule.Execute(() => paper.RemoveFromClassList("preview--away")).StartingIn(SlideInDelayMilliseconds);
            Refresh(snapshot);
        }

        public void Close()
        {
            playerId = "";
            overlay.style.display = DisplayStyle.None;
            paper.AddToClassList("preview--away");
        }

        public void Refresh(MatchSnapshot snapshot)
        {
            if (!IsOpen) return;
            PlayerSummary player = Array.Find(snapshot.players, candidate => candidate.playerId == playerId);
            if (player == null || snapshot.phase == MatchPhase.Finished) { Close(); return; }

            var markedCells = new bool[TombalaTicket.CellCount];
            for (int cell = 0; cell < markedCells.Length; cell++) markedCells[cell] = player.IsMarked(cell);
            ticket.SetColor(player.ticketColor);
            ticket.Show(player.ticketCells, markedCells);
            nameLabel.text = player.displayName;
            scoreLabel.text = player.score + " puan";
            icons.Show(player, snapshot);
        }
    }
}
