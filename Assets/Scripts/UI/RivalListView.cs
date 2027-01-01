using System;
using System.Collections.Generic;
using Tombala.Rules;
using Tombala.Steam;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Soldaki küçük tombala kartları: rakiplerin gerçek kartları, koydukları taşlarla. Solunda Steam görseli, yoksa adının baş harfi durur. Basınca kart büyür; saldırı kartı oynanıyorsa hedef seçilir.</summary>
    public sealed class RivalListView
    {
        const long GreetBounceMilliseconds = 420;

        /// <summary>Bir rakibe basıldı. Değer: kimliği.</summary>
        public event Action<string> RivalClicked;

        readonly List<MiniTicket> tickets = new List<MiniTicket>();

        sealed class MiniTicket
        {
            public Button Root;
            /// <summary>Tuşun içinde oynayan kağıt. Tuşun kendisi hep yerinde durur.</summary>
            public VisualElement Body;
            public VisualElement Paper;
            public VisualElement AvatarImage;
            public Label AvatarInitial;
            public Texture2D ShownAvatar;
            public Label Name;
            public StatusIconsView Icons;
            public List<Label> Cells;
            public string PlayerId;
            public int ColorIndex = -1;
        }

        public RivalListView(VisualElement root)
        {
            for (int index = 0; index < MatchSettings.MaxPlayers - 1; index++)
            {
                var ticketRoot = root.Q<Button>("Rival" + index);
                var ticket = new MiniTicket
                {
                    Root = ticketRoot,
                    Body = ticketRoot.Q(className: "rival"),
                    Paper = ticketRoot.Q(className: "rival__paper"),
                    AvatarImage = ticketRoot.Q("AvatarImage"),
                    AvatarInitial = ticketRoot.Q<Label>("AvatarInitial"),
                    Name = ticketRoot.Q<Label>("RivalName"),
                    Icons = new StatusIconsView(ticketRoot),
                    Cells = ticketRoot.Query<Label>(className: "mini").ToList()
                };
                ticketRoot.clicked += () => RivalClicked?.Invoke(ticket.PlayerId);
                tickets.Add(ticket);
            }
            root.schedule.Execute(() => root.ToggleInClassList("rivals--bounce")).Every(GreetBounceMilliseconds);
        }

        public void Show(MatchSnapshot snapshot, bool isPickingTarget)
        {
            int ticketIndex = 0;
            foreach (PlayerSummary player in snapshot.players)
            {
                if (player.playerId == snapshot.localPlayerId || ticketIndex >= tickets.Count) continue;
                ShowTicket(tickets[ticketIndex++], player, snapshot, isPickingTarget);
            }
            for (; ticketIndex < tickets.Count; ticketIndex++) tickets[ticketIndex].Root.style.display = DisplayStyle.None;
        }

        static void ShowTicket(MiniTicket ticket, PlayerSummary player, MatchSnapshot snapshot, bool isPickingTarget)
        {
            ticket.PlayerId = player.playerId;
            ticket.Root.style.display = DisplayStyle.Flex;
            ticket.Name.text = player.displayName;
            ShowAvatar(ticket, player);
            if (ticket.ColorIndex != player.ticketColor)
            {
                ticket.Paper.RemoveFromClassList(TicketColors.MiniClass(ticket.ColorIndex));
                ticket.Paper.AddToClassList(TicketColors.MiniClass(player.ticketColor));
                ticket.ColorIndex = player.ticketColor;
            }
            ticket.Icons.Show(player, snapshot);
            for (int cell = 0; cell < ticket.Cells.Count; cell++)
            {
                int number = player.ticketCells[cell];
                ticket.Cells[cell].text = number == 0 ? "" : number.ToString();
                ticket.Cells[cell].EnableInClassList("mini--empty", number == 0);
                ticket.Cells[cell].EnableInClassList("mini--marked", player.IsMarked(cell));
            }
            bool canBeTargeted = isPickingTarget && player.immuneDrawsLeft == 0;
            ticket.Body.EnableInClassList("rival--target", canBeTargeted);
            bool isGreeting = snapshot.activeEvent == HouseEventType.Greeting && snapshot.phase == MatchPhase.Drawing;
            ticket.Body.EnableInClassList("rival--to-greet", isGreeting && !player.isGreeted);
            ticket.Body.EnableInClassList("rival--greeted", isGreeting && player.isGreeted);
            ticket.Body.EnableInClassList("rival--untargetable", isPickingTarget && !canBeTargeted);
        }

        /// <summary>Steam görseli arkada yüklenir, gelene kadar ve botlarda baş harf görünür.</summary>
        static void ShowAvatar(MiniTicket ticket, PlayerSummary player)
        {
            Texture2D avatar = SteamService.AvatarOf(player.playerId);
            ticket.AvatarInitial.text = avatar == null && player.displayName != "" ? player.displayName.Substring(0, 1) : "";
            if (ticket.ShownAvatar == avatar) return;
            ticket.ShownAvatar = avatar;
            ticket.AvatarImage.style.backgroundImage = avatar == null ? StyleKeyword.Null : new StyleBackground(avatar);
        }
    }
}
