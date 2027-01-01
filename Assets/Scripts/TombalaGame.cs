using System;
using System.Threading.Tasks;
using Tombala.Audio;
using Tombala.Session;
using Tombala.Steam;
using Tombala.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala
{
    /// <summary>Sahnedeki tek script: menü, lobi ve oyun ekranı arasında geçer, açık odayı her karede ilerletir.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class TombalaGame : MonoBehaviour
    {
        const string FallbackName = "Oyuncu"; // Steam kapalıysa

        readonly SteamLobby steamLobby = new SteamLobby();
        GameSounds sounds;
        MainMenuView mainMenu;
        LobbyView lobby;
        MatchView matchView;
        IRoomSession session;
        RoomState currentRoom;

        /// <summary>Her masa değişiminde artar: Steam cevabı gelene kadar başka masaya geçildiyse eski cevap yok sayılır.</summary>
        int openRequestNumber;

        static string LocalName => SteamService.IsReady ? SteamService.PersonaName : FallbackName;

        void Awake() => Application.runInBackground = true; // pencere arkadayken çekilişler ve ağ durmasın

        void OnEnable()
        {
            if (!TryGetComponent(out sounds)) sounds = gameObject.AddComponent<GameSounds>();
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;

            mainMenu = new MainMenuView(root.Q("MainMenu"), Application.isEditor || Debug.isDebugBuild);
            mainMenu.CreateRoomRequested += () => OpenSteamRoom(async () => await steamLobby.CreateRoomAsync(), "Masa kuruluyor...");
            mainMenu.JoinByCodeRequested += JoinByClipboardCode;
            mainMenu.JoinFriendRequested += JoinSteamRoom;
            mainMenu.PlayWithBotsRequested += OpenBotRoom;
            mainMenu.TicketTorn += () => sounds.Play(SoundNames.TicketTear);
            mainMenu.QuitRequested += Application.Quit;
            mainMenu.CreateLocalRoomRequested += OpenLocalRoom;
            mainMenu.JoinLocalRoomRequested += () => OpenRoom(new ClientRoom(LocalName + " 2", new LoopbackClientTransport(), new UnityJsonConverter()));

            lobby = new LobbyView(root.Q("Lobby"));
            lobby.InviteRequested += steamLobby.OpenInviteWindow;
            lobby.LeaveRequested += () => LeaveRoom();
            lobby.ReadyRequested += isReady =>
            {
                sounds.Play(SoundNames.TicketTear);
                session?.SetReady(isReady);
            };
            matchView = new MatchView(root.Q("Match"), root.Q("Stage"), sounds);
            matchView.LeaveRequested += () => LeaveRoom();
            AddButtonSounds(root);

            SteamService.AvatarLoaded += lobby.Refresh;
            steamLobby.JoinRequested += JoinSteamRoom;
            steamLobby.StartListening();
            LeaveRoom();
        }

        void OnDisable()
        {
            CloseSession();
            SteamService.AvatarLoaded -= lobby.Refresh;
            steamLobby.JoinRequested -= JoinSteamRoom;
            steamLobby.StopListening();
        }

        /// <summary>Kağıt tuşların hepsi aynı sesi verir. Koparılan biletlerin, taşların ve kartların kendi sesi vardır.</summary>
        void AddButtonSounds(VisualElement root)
        {
            const float hoverVolume = 0.35f;
            root.Query<Button>(className: "note").ForEach(button =>
            {
                if (button.name != "ReadyButton" && button.name != "SettingsButton") button.clicked += () => sounds.Play(SoundNames.Button);
            });
            root.Query<Button>().ForEach(button =>
            {
                bool isTicketCell = button.ClassListContains("cell");
                if (!isTicketCell) button.RegisterCallback<PointerEnterEvent>(pointerEvent => sounds.Play(SoundNames.Hover, hoverVolume));
            });
        }

        void Update() => session?.Tick(Time.unscaledDeltaTime);

        // ---------------------------------------------------------------- Masa açma

        void OpenBotRoom()
        {
            var room = new HostRoom("local", LocalName);
            room.ChangeBotCount(1);
            room.ChangeBotCount(1);
            room.ChangeBotCount(1);
            OpenRoom(room);
        }

        void OpenLocalRoom()
        {
            try { OpenRoom(new HostRoom("local", LocalName, new LoopbackHostTransport(), new UnityJsonConverter())); }
            catch (System.Net.Sockets.SocketException) { mainMenu.Show("Bu bilgisayarda zaten bir deneme masası açık."); }
        }

        void JoinByClipboardCode()
        {
            if (SteamLobby.TryParseRoomCode(GUIUtility.systemCopyBuffer, out ulong lobbyId)) JoinSteamRoom(lobbyId);
            else mainMenu.Show("Panoda masa kodu yok. Kodu kopyala, sonra tekrar bas.");
        }

        void JoinSteamRoom(ulong lobbyId) => OpenSteamRoom(async () => await steamLobby.JoinRoomAsync(lobbyId), "Masaya oturuluyor...");

        async void OpenSteamRoom(Func<Task<IRoomSession>> open, string busyMessage)
        {
            LeaveRoom(); // oyundayken davet kabul edildiyse önce eski masadan kalk
            int requestNumber = openRequestNumber;
            mainMenu.SetBusy(true, busyMessage);
            try
            {
                IRoomSession room = await open();
                if (this != null && requestNumber == openRequestNumber) OpenRoom(room);
                else
                {
                    room.Leave();
                    if (session == null) steamLobby.Leave();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Tombala] Masa açılamadı: " + exception);
                if (this != null && requestNumber == openRequestNumber)
                    LeaveRoom(exception is InvalidOperationException ? exception.Message : "Steam bağlantısında sorun çıktı, tekrar dene.");
            }
        }

        void OpenRoom(IRoomSession room)
        {
            openRequestNumber++;
            session = room;
            session.RoomChanged += OnRoomChanged;
            session.Closed += OnRoomClosed;
            matchView.Bind(session);
            lobby.Bind(session as HostRoom, steamLobby.RoomCode);
            if (session.Room != null) OnRoomChanged(session.Room);
            else mainMenu.SetBusy(true, "Masaya oturuluyor..."); // host'tan ilk cevap bekleniyor
        }

        // ---------------------------------------------------------------- Ekran geçişi

        void OnRoomChanged(RoomState room)
        {
            PlayRoomSounds(room);
            currentRoom = room;
            mainMenu.Hide();
            lobby.Show(room);
            if (!room.isInMatch) matchView.ClearMatch();
            ShowCurrentScreen(room);
        }

        void PlayRoomSounds(RoomState room)
        {
            if (currentRoom == null) return;
            int change = room.members.Length - currentRoom.members.Length;
            if (change > 0) sounds.Play(SoundNames.PlayerJoin);
            else if (change < 0) sounds.Play(SoundNames.PlayerLeave);
            if (room.isInMatch && !currentRoom.isInMatch) sounds.Play(SoundNames.MatchStart);
        }

        /// <summary>El başlayınca ilk durum paketi oda paketinden biraz sonra gelir, o yüzden durum gelince de bakılır.</summary>
        void LateUpdate()
        {
            if (currentRoom != null) ShowCurrentScreen(currentRoom);
        }

        void ShowCurrentScreen(RoomState room)
        {
            bool isPlaying = room.isInMatch && matchView.HasMatch;
            matchView.SetVisible(isPlaying);
            lobby.SetVisible(!isPlaying);
        }

        void OnRoomClosed(string reason) => LeaveRoom(reason);

        void LeaveRoom(string message = "")
        {
            openRequestNumber++;
            CloseSession();
            lobby.SetVisible(false);
            matchView.SetVisible(false);
            mainMenu.Show(message);
        }

        void CloseSession()
        {
            matchView.Unbind();
            currentRoom = null;
            if (session != null)
            {
                session.RoomChanged -= OnRoomChanged;
                session.Closed -= OnRoomClosed;
                session.Leave();
                session = null;
            }
            steamLobby.Leave();
        }
    }
}
