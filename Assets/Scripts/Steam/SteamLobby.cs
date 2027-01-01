using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
using Tombala.Rules;
using Tombala.Session;

namespace Tombala.Steam
{
    /// <summary>Bir arkadaşın açık masası (ana menüdeki liste).</summary>
    public readonly struct FriendRoom
    {
        public readonly string FriendName;
        public readonly ulong LobbyId;

        public FriendRoom(string friendName, ulong lobbyId)
        {
            FriendName = friendName;
            LobbyId = lobbyId;
        }
    }

    /// <summary>
    /// Steam lobisi: arkadaşların masayı bulmasını sağlar. Oyunun kendisi lobiden değil, SteamHostTransport'tan geçer.
    /// Lobi verisinde host'un kimliği ve giriş anahtarı durur. Anahtarı sadece lobiye girebilen görür, host da onunla tanır.
    /// </summary>
    public sealed class SteamLobby
    {
        const string GameKey = "game", GameValue = "berke_tombala"; // 480'i herkes kullanıyor: başka oyunların lobisine girmeyelim
        const string HostKey = "host", JoinKeyKey = "join_key";

        /// <summary>Arkadaş daveti kabul edildi ya da arkadaş listesinden "katıl" denildi.</summary>
        public event Action<ulong> JoinRequested;

        Lobby? lobby;

        public string RoomCode => lobby.HasValue ? lobby.Value.Id.Value.ToString() : "";
        public static bool CanOpenInviteWindow => SteamService.IsReady && SteamUtils.IsOverlayEnabled;

        public void StartListening()
        {
            if (SteamService.IsReady) SteamFriends.OnGameLobbyJoinRequested += OnJoinRequested;
        }

        public void StopListening()
        {
            if (SteamService.IsReady) SteamFriends.OnGameLobbyJoinRequested -= OnJoinRequested;
        }

        void OnJoinRequested(Lobby requestedLobby, SteamId friendId) => JoinRequested?.Invoke(requestedLobby.Id.Value);

        /// <summary>Lobi kurar ve host odasını döndürür. Olmazsa InvalidOperationException, mesajı oyuncuya gösterilir.</summary>
        public async Task<HostRoom> CreateRoomAsync()
        {
            Lobby? created = await SteamMatchmaking.CreateLobbyAsync(MatchSettings.MaxPlayers);
            if (!created.HasValue) throw new InvalidOperationException("Steam lobisi kurulamadı, tekrar dene.");

            string joinKey = Guid.NewGuid().ToString("N");
            Lobby newLobby = created.Value;
            newLobby.SetData(GameKey, GameValue);
            newLobby.SetData(HostKey, SteamService.LocalSteamId.ToString());
            newLobby.SetData(JoinKeyKey, joinKey);
            newLobby.SetFriendsOnly();
            newLobby.SetJoinable(true);
            lobby = newLobby;
            return new HostRoom(SteamService.LocalSteamId.ToString(), SteamService.PersonaName, new SteamHostTransport(), new UnityJsonConverter(), joinKey);
        }

        public async Task<ClientRoom> JoinRoomAsync(ulong lobbyId)
        {
            Lobby? joined = await SteamMatchmaking.JoinLobbyAsync(lobbyId);
            if (!joined.HasValue) throw new InvalidOperationException("Masa bulunamadı ya da dolu.");
            if (joined.Value.GetData(GameKey) != GameValue || !ulong.TryParse(joined.Value.GetData(HostKey), out ulong hostSteamId))
            {
                joined.Value.Leave();
                throw new InvalidOperationException("Bu kod bir tombala masası değil.");
            }
            lobby = joined.Value;
            return new ClientRoom(SteamService.PersonaName, new SteamClientTransport(hostSteamId), new UnityJsonConverter(), joined.Value.GetData(JoinKeyKey));
        }

        public void OpenInviteWindow()
        {
            if (lobby.HasValue) SteamFriends.OpenGameInviteOverlay(lobby.Value.Id);
        }

        public void Leave()
        {
            if (lobby.HasValue && SteamClient.IsValid) lobby.Value.Leave();
            lobby = null;
        }

        /// <summary>Şu an bir lobide olan arkadaşlar. 480 ile başka bir şey deneyen arkadaş da çıkabilir, girişte elenir.</summary>
        public static List<FriendRoom> FindFriendRooms()
        {
            var rooms = new List<FriendRoom>();
            if (!SteamService.IsReady) return rooms;
            foreach (Friend friend in SteamFriends.GetFriends())
            {
                Friend.FriendGameInfo? gameInfo = friend.GameInfo;
                if (!gameInfo.HasValue || !friend.IsPlayingThisGame) continue;
                Lobby? friendLobby = gameInfo.Value.Lobby;
                if (!friendLobby.HasValue) continue;
                ulong lobbyId = friendLobby.Value.Id.Value;
                if (lobbyId != 0 && !rooms.Exists(room => room.LobbyId == lobbyId)) rooms.Add(new FriendRoom(friend.Name, lobbyId));
            }
            return rooms;
        }

        /// <summary>Panodaki yazıdan masa kodunu bulur (yanında başka kelimeler olabilir).</summary>
        public static bool TryParseRoomCode(string text, out ulong lobbyId)
        {
            lobbyId = 0;
            foreach (string word in (text ?? "").Split(' ', '\n', '\r', '\t', ':'))
                if (word.Length >= 15 && ulong.TryParse(word, out lobbyId)) return true;
            return false;
        }
    }
}
