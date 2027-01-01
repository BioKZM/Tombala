using System;
using System.Collections.Generic;
using Tombala.Steam;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Açılış ekranı: masa kur, koda ya da arkadaşa katıl, botlarla oyna.</summary>
    public sealed class MainMenuView
    {
        const long FriendRoomRefreshMilliseconds = 2000;
        const long TearMilliseconds = 330; // USS'teki kopma süresi

        const string TornClass = "menu-ticket--torn";

        public event Action TicketTorn;
        public event Action CreateRoomRequested;
        public event Action JoinByCodeRequested;
        public event Action<ulong> JoinFriendRequested;
        public event Action PlayWithBotsRequested;
        public event Action QuitRequested;
        public event Action CreateLocalRoomRequested;
        public event Action JoinLocalRoomRequested;

        readonly VisualElement root;
        readonly Label statusLabel;
        readonly Button createButton, joinByCodeButton;
        readonly Button[] friendButtons = new Button[3];
        List<FriendRoom> friendRooms = new List<FriendRoom>();
        bool isVisible, isBusy;

        public MainMenuView(VisualElement root, bool showLocalTestButtons)
        {
            this.root = root;
            statusLabel = root.Q<Label>("StatusLabel");
            createButton = root.Q<Button>("CreateRoomButton");
            joinByCodeButton = root.Q<Button>("JoinByCodeButton");
            TearOnClick(createButton, () => CreateRoomRequested?.Invoke());
            TearOnClick(joinByCodeButton, () => JoinByCodeRequested?.Invoke());
            TearOnClick(root.Q<Button>("BotsButton"), () => PlayWithBotsRequested?.Invoke());
            TearOnClick(root.Q<Button>("QuitButton"), () => QuitRequested?.Invoke());
            root.Q<Button>("LocalCreateButton").clicked += () => CreateLocalRoomRequested?.Invoke();
            root.Q<Button>("LocalJoinButton").clicked += () => JoinLocalRoomRequested?.Invoke();
            root.Q("LocalTest").style.display = showLocalTestButtons ? DisplayStyle.Flex : DisplayStyle.None;
            for (int index = 0; index < friendButtons.Length; index++)
            {
                int friendIndex = index;
                friendButtons[index] = root.Q<Button>("FriendRoom" + index);
                friendButtons[index].clicked += () =>
                {
                    if (!isBusy && friendIndex < friendRooms.Count) JoinFriendRequested?.Invoke(friendRooms[friendIndex].LobbyId);
                };
            }
            root.schedule.Execute(RefreshFriendRooms).Every(FriendRoomRefreshMilliseconds);
        }

        /// <summary>Bilet önce koparılır, sonra işini yapar. Menü yeniden açılınca bilet yerine döner.</summary>
        void TearOnClick(Button ticket, Action action)
        {
            ticket.clicked += () =>
            {
                if (isBusy || ticket.ClassListContains(TornClass)) return;
                TicketTorn?.Invoke();
                ticket.AddToClassList(TornClass);
                ticket.schedule.Execute(() =>
                {
                    action();
                    if (isVisible) ticket.RemoveFromClassList(TornClass);
                }).StartingIn(TearMilliseconds);
            };
        }

        /// <summary>Mesaj boşsa Steam durumu yazar.</summary>
        public void Show(string message = "")
        {
            isVisible = true;
            root.style.display = DisplayStyle.Flex;
            root.Query<Button>(className: "menu-ticket").ForEach(ticket => ticket.RemoveFromClassList(TornClass));
            SetBusy(false, message);
            RefreshFriendRooms();
        }

        public void Hide()
        {
            isVisible = false;
            root.style.display = DisplayStyle.None;
        }

        /// <summary>Steam'den cevap beklerken ikinci kez basılmasın.</summary>
        public void SetBusy(bool busy, string message)
        {
            isBusy = busy;
            createButton.SetEnabled(SteamService.IsReady && !busy);
            joinByCodeButton.SetEnabled(SteamService.IsReady && !busy);
            if (string.IsNullOrEmpty(message))
                message = SteamService.IsReady ? "Steam: " + SteamService.PersonaName : "Steam kapalı, açıp oyunu yeniden başlat";
            statusLabel.text = message;
        }

        void RefreshFriendRooms()
        {
            if (!isVisible) return;
            friendRooms = SteamLobby.FindFriendRooms();
            for (int index = 0; index < friendButtons.Length; index++)
            {
                bool hasRoom = index < friendRooms.Count;
                friendButtons[index].style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasRoom) friendButtons[index].Q<Label>().text = friendRooms[index].FriendName + " masada";
            }
        }
    }
}
