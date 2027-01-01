using System;
using System.Collections.Generic;
using Tombala.Audio;
using Tombala.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>El başı: kağıtlar açık olarak ortaya serilir, herkes birini kapar. Alınan kağıdın üstünde alanın adı yazar.</summary>
    public sealed class TicketTableView
    {
        const long DealSpacingMilliseconds = 110, FirstDealMilliseconds = 80;
        const float OthersVolume = 0.45f;

        /// <summary>Oyuncu bir kağıda bastı. Değer: kağıdın sırası.</summary>
        public event Action<int> TicketPicked;

        readonly VisualElement root;
        readonly Label title, secondsLabel;
        readonly List<PaperOnTable> papers = new List<PaperOnTable>();
        readonly GameSounds sounds;
        bool isOpen;

        sealed class PaperOnTable
        {
            public Button Root;
            public VisualElement Paper;
            public Label Owner;
            public List<Label> Cells;
            public string OwnerPlayerId = "";
        }

        public TicketTableView(VisualElement root, GameSounds sounds)
        {
            this.root = root;
            this.sounds = sounds;
            title = root.Q<Label>("TicketTableTitle");
            secondsLabel = root.Q<Label>("TicketTableSeconds");
            for (int index = 0; index < MatchSettings.MaxPlayers; index++)
            {
                int ticketIndex = index;
                var button = root.Q<Button>("TableTicket" + index);
                button.clicked += () => TicketPicked?.Invoke(ticketIndex);
                papers.Add(new PaperOnTable
                {
                    Root = button,
                    Paper = button.Q(className: "rival__paper"),
                    Owner = button.Q<Label>("RivalName"),
                    Cells = button.Query<Label>(className: "mini").ToList()
                });
            }
        }

        public void Show(MatchSnapshot snapshot)
        {
            if (!isOpen) LayOut(snapshot);
            bool hasPicked = Array.Exists(snapshot.tableTickets, ticket => ticket.ownerPlayerId == snapshot.localPlayerId);
            title.text = hasPicked ? "Kartını aldın" : "Kartını seç";
            secondsLabel.text = Mathf.CeilToInt(snapshot.secondsToNextStep).ToString();
            for (int index = 0; index < papers.Count && index < snapshot.tableTickets.Length; index++)
                ShowOwner(papers[index], snapshot.tableTickets[index].ownerPlayerId, snapshot, hasPicked);
        }

        public void Close()
        {
            isOpen = false;
            root.style.display = DisplayStyle.None;
        }

        void LayOut(MatchSnapshot snapshot)
        {
            isOpen = true;
            root.style.display = DisplayStyle.Flex;
            for (int index = 0; index < papers.Count; index++)
            {
                PaperOnTable paper = papers[index];
                bool isUsed = index < snapshot.tableTickets.Length;
                paper.Root.style.display = isUsed ? DisplayStyle.Flex : DisplayStyle.None;
                if (!isUsed) continue;
                TableTicket ticket = snapshot.tableTickets[index];
                paper.OwnerPlayerId = ticket.ownerPlayerId;
                for (int color = 0; color < MatchSettings.MaxPlayers; color++) paper.Paper.EnableInClassList(TicketColors.MiniClass(color), color == ticket.color);
                for (int cell = 0; cell < paper.Cells.Count; cell++)
                {
                    paper.Cells[cell].text = ticket.cells[cell] == 0 ? "" : ticket.cells[cell].ToString();
                    paper.Cells[cell].EnableInClassList("mini--empty", ticket.cells[cell] == 0);
                }
                Deal(paper.Root, index);
            }
        }

        void Deal(VisualElement paper, int index)
        {
            paper.AddToClassList("table-ticket--away");
            paper.schedule.Execute(() =>
            {
                paper.RemoveFromClassList("table-ticket--away");
                if (isOpen) sounds.Play(SoundNames.TicketDeal);
            }).StartingIn(FirstDealMilliseconds + index * DealSpacingMilliseconds);
        }

        void ShowOwner(PaperOnTable paper, string ownerPlayerId, MatchSnapshot snapshot, bool hasPicked)
        {
            bool isMine = ownerPlayerId == snapshot.localPlayerId, isTaken = ownerPlayerId != "";
            paper.Owner.text = GameTexts.NameOf(ownerPlayerId, snapshot);
            paper.Root.EnableInClassList("table-ticket--mine", isMine);
            paper.Root.EnableInClassList("table-ticket--taken", isTaken && !isMine);
            paper.Root.EnableInClassList("table-ticket--free", !isTaken && !hasPicked);
            if (paper.OwnerPlayerId == ownerPlayerId) return;
            paper.OwnerPlayerId = ownerPlayerId;
            sounds.Play(SoundNames.TicketTear, isMine ? 1f : OthersVolume);
        }
    }
}
