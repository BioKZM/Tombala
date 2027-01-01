using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace Tombala.Steam
{
    /// <summary>
    /// Steam'e bağlanma, oyuncu adı ve avatarlar (Capital Empire'daki SteamService'in sadeleşmiş hali).
    /// Sahneye bir şey koymaya gerek yok, oyun açılınca kendini kurar. Steam kapalıysa IsReady false kalır, botlu oyun yine çalışır.
    /// </summary>
    public static class SteamService
    {
        /// <summary>480 = Valve'in herkese açık test oyunu (Spacewar). Oyunun kendi App ID'si olursa burası değişir.</summary>
        public const uint AppId = 480;

        public static bool IsReady { get; private set; }
        public static string PersonaName { get; private set; } = "";
        public static ulong LocalSteamId { get; private set; }

        /// <summary>Yeni bir avatar yüklendi.</summary>
        public static event Action AvatarLoaded;

        static readonly Dictionary<ulong, Texture2D> avatars = new Dictionary<ulong, Texture2D>();
        static readonly HashSet<ulong> loadingAvatars = new HashSet<ulong>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            IsReady = false;
            AvatarLoaded = null;
            avatars.Clear();
            loadingAvatars.Clear();
            try
            {
                if (!SteamClient.IsValid) SteamClient.Init(AppId, true); // true: Steam olayları kendiliğinden işlenir
            }
            catch (Exception exception)
            {
                Debug.Log("[Steam] Bağlanılamadı, sadece botlu oyun açık: " + exception.Message);
                return;
            }
            IsReady = true;
            PersonaName = SteamClient.Name;
            LocalSteamId = SteamClient.SteamId.Value;
            SteamNetworkingUtils.InitRelayNetworkAccess(); // ilk bağlantı beklemesin
            Application.quitting += Shutdown;
            Debug.Log("[Steam] Bağlandı: " + PersonaName);
        }

        static void Shutdown()
        {
            Application.quitting -= Shutdown;
            IsReady = false;
            if (SteamClient.IsValid) SteamClient.Shutdown();
        }

        /// <summary>Yüklenmiş avatar. Yoksa null döner ve arkada yükler, bitince AvatarLoaded tetiklenir.</summary>
        public static Texture2D AvatarOf(string playerId)
        {
            if (!IsReady || !ulong.TryParse(playerId, out ulong steamId)) return null;
            if (avatars.TryGetValue(steamId, out Texture2D avatar)) return avatar;
            if (loadingAvatars.Add(steamId)) LoadAvatar(steamId);
            return null;
        }

        static async void LoadAvatar(ulong steamId)
        {
            try
            {
                Steamworks.Data.Image? image = await SteamFriends.GetLargeAvatarAsync(steamId);
                if (!image.HasValue || !IsReady) return;
                avatars[steamId] = CreateTexture(image.Value);
                AvatarLoaded?.Invoke();
            }
            catch (Exception exception) { Debug.LogWarning("[Steam] Avatar alınamadı: " + exception.Message); }
        }

        /// <summary>Steam satırları yukarıdan aşağıya, Unity aşağıdan yukarıya dizer: satırlar ters çevrilir.</summary>
        static Texture2D CreateTexture(Steamworks.Data.Image image)
        {
            int width = (int)image.Width, height = (int)image.Height, rowBytes = width * 4;
            var flippedPixels = new byte[image.Data.Length];
            for (int row = 0; row < height; row++)
                Buffer.BlockCopy(image.Data, row * rowBytes, flippedPixels, (height - 1 - row) * rowBytes, rowBytes);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "SteamAvatar", wrapMode = TextureWrapMode.Clamp };
            texture.LoadRawTextureData(flippedPixels);
            texture.Apply();
            return texture;
        }
    }
}
