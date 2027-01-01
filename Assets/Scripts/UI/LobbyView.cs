using System;
using Tombala.Rules;
using Tombala.Session;
using Tombala.Steam;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Masa: kim oturuyor, ayarlar ne. Ayarları ve başlatmayı sadece masa sahibi değiştirir.</summary>
    public sealed class LobbyView
    {
        const long CopiedMessageMilliseconds = 1500;

        public event Action InviteRequested;
        public event Action LeaveRequested;

        /// <summary>Oyuncu kendi kartını kopardı (hazır) ya da yerine koydu.</summary>
        public event Action<bool> ReadyRequested;

        readonly VisualElement root;
        readonly Seat[] seats = new Seat[MatchSettings.MaxPlayers];
        readonly Label botCountLabel, handfulTimeLabel, roundCountLabel, modeLabel, waitingLabel, copyLabel;
        readonly Button startButton, readyButton, inviteButton, copyButton;
        HostRoom hostRoom;
        string roomCode = "";
        RoomState room;

        sealed class Seat
        {
            public VisualElement Root, Avatar;
            public Label Name, Note;
        }

        public LobbyView(VisualElement root)
        {
            this.root = root;
            for (int index = 0; index < seats.Length; index++)
            {
                VisualElement seatRoot = root.Q("Seat" + index);
                seats[index] = new Seat { Root = seatRoot, Avatar = seatRoot.Q("SeatAvatar"), Name = seatRoot.Q<Label>("SeatName"), Note = seatRoot.Q<Label>("SeatNote") };
            }
            botCountLabel = root.Q<Label>("BotCountLabel");
            handfulTimeLabel = root.Q<Label>("HandfulTimeLabel");
            roundCountLabel = root.Q<Label>("RoundCountLabel");
            modeLabel = root.Q<Label>("ModeLabel");
            waitingLabel = root.Q<Label>("WaitingLabel");
            startButton = root.Q<Button>("StartButton");
            readyButton = root.Q<Button>("ReadyButton");
            readyButton.clicked += () => ReadyRequested?.Invoke(!IsLocalReady);
            inviteButton = root.Q<Button>("InviteButton");
            copyButton = root.Q<Button>("CopyCodeButton");
            copyLabel = copyButton.Q<Label>();

            root.Q<Button>("BotCountDown").clicked += () => hostRoom?.ChangeBotCount(-1);
            root.Q<Button>("BotCountUp").clicked += () => hostRoom?.ChangeBotCount(1);
            root.Q<Button>("HandfulTimeDown").clicked += () => hostRoom?.ChangeSecondsPerHandful(-1);
            root.Q<Button>("HandfulTimeUp").clicked += () => hostRoom?.ChangeSecondsPerHandful(1);
            root.Q<Button>("RoundCountDown").clicked += () => hostRoom?.ChangeRoundCount(-1);
            root.Q<Button>("RoundCountUp").clicked += () => hostRoom?.ChangeRoundCount(1);
            root.Q<Button>("ModeDown").clicked += () => hostRoom?.ToggleHouseEvents();
            root.Q<Button>("ModeUp").clicked += () => hostRoom?.ToggleHouseEvents();
            startButton.clicked += () => hostRoom?.StartMatch();
            inviteButton.clicked += () => InviteRequested?.Invoke();
            copyButton.clicked += CopyCode;
            root.Q<Button>("LobbyLeaveButton").clicked += () => LeaveRequested?.Invoke();
        }

        /// <summary>hostRoom sadece masayı kuranda doludur. Kod boşsa (botlu oyun) davet butonları gizlenir.</summary>
        public void Bind(HostRoom hostRoom, string roomCode)
        {
            this.hostRoom = hostRoom;
            this.roomCode = roomCode;
            root.EnableInClassList("lobby--guest", hostRoom == null);
            SetVisible(copyButton, roomCode != "");
            SetVisible(inviteButton, roomCode != "" && SteamLobby.CanOpenInviteWindow);
        }

        public void SetVisible(bool isVisible) => SetVisible(root, isVisible);

        public void Show(RoomState newRoom)
        {
            room = newRoom;
            int botCount = 0;
            for (int index = 0; index < seats.Length; index++)
            {
                RoomMember member = index < room.members.Length ? room.members[index] : null;
                if (member != null && member.isBot) botCount++;
                ShowSeat(seats[index], member);
            }
            botCountLabel.text = botCount == 0 ? "Yok" : botCount.ToString();
            handfulTimeLabel.text = room.secondsPerHandful + " sn";
            roundCountLabel.text = room.roundCount.ToString();
            modeLabel.text = room.houseEventsEnabled ? "Olaylı" : "Klasik";

            bool canStart = hostRoom != null && hostRoom.CanStart;
            SetVisible(startButton, canStart);
            bool canBeReady = hostRoom == null && !room.isInMatch;
            SetVisible(readyButton, canBeReady);
            if (canBeReady) readyButton.Q<Label>().text = IsLocalReady ? "GERİ KOY" : "KARTINI KOPAR";
            string waitingText = WaitingText(canStart);
            string lengthText = room.isInMatch ? "" : "Yaklaşık " + room.estimatedMinutes + " dakika";
            waitingLabel.text = waitingText == "" ? lengthText : waitingText + "\n" + lengthText;
        }

        bool IsLocalReady => Array.Exists(room.members, member => member.playerId == room.localPlayerId && member.isReady);

        string WaitingText(bool canStart)
        {
            if (room.isInMatch) return "Oyun sürüyor, sıradaki ele girersin";
            int notReadyCount = Array.FindAll(room.members, member => !member.isReady).Length;
            if (notReadyCount > 0) return notReadyCount + " kişi bekleniyor";
            if (hostRoom != null) return canStart ? "" : "En az iki kişi lazım";
            return "Masa sahibi bekleniyor";
        }

        /// <summary>Avatar sonradan yüklenince.</summary>
        public void Refresh()
        {
            if (room != null) Show(room);
        }

        void ShowSeat(Seat seat, RoomMember member)
        {
            seat.Root.EnableInClassList("seat--empty", member == null);
            seat.Root.EnableInClassList("seat--ready", member != null && member.isReady);
            seat.Name.text = member == null ? "boş sandalye" : member.displayName;
            seat.Note.text = member == null ? "" : NoteOf(member);
            Texture2D avatar = member == null || member.isBot ? null : SteamService.AvatarOf(member.playerId);
            seat.Avatar.style.backgroundImage = avatar == null ? StyleKeyword.Null : new StyleBackground(avatar);
        }

        static string NoteOf(RoomMember member)
        {
            if (member.totalScore > 0) return member.totalScore + " puan";
            return member.isBot ? "bot" : "";
        }

        void CopyCode()
        {
            GUIUtility.systemCopyBuffer = roomCode;
            copyLabel.text = "kopyalandı";
            copyButton.schedule.Execute(() => copyLabel.text = "masa kodunu kopyala").StartingIn(CopiedMessageMilliseconds);
        }

        static void SetVisible(VisualElement element, bool isVisible) => element.style.display = isVisible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
