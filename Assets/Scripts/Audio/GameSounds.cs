using System.Collections.Generic;
using UnityEngine;

namespace Tombala.Audio
{
    /// <summary>Oyun seslerini çalar. Adları SoundNames'te, dosyaları Resources/Audio içindedir.</summary>
    [DisallowMultipleComponent]
    public sealed class GameSounds : MonoBehaviour
    {
        const string Folder = "Audio", MutedKey = "tombala_muted", VolumeKey = "tombala_volume";
        const int VoiceCount = 10;

        readonly Dictionary<string, List<AudioClip>> clipsByName = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        int nextVoice;

        public bool IsMuted { get; private set; }
        public float Volume { get; private set; }

        void Awake()
        {
            IsMuted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            Volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>(Folder)) AddClip(clip);
            for (int index = 0; index < VoiceCount; index++) voices[index] = CreateSource();
        }

        void AddClip(AudioClip clip)
        {
            int separator = clip.name.LastIndexOf('_');
            string soundName = separator > 0 ? clip.name.Substring(0, separator) : clip.name;
            if (!clipsByName.TryGetValue(soundName, out List<AudioClip> clips)) clipsByName[soundName] = clips = new List<AudioClip>();
            clips.Add(clip);
        }

        AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        AudioClip PickClip(string soundName) =>
            clipsByName.TryGetValue(soundName, out List<AudioClip> clips) ? clips[Random.Range(0, clips.Count)] : null;

        public void Play(string soundName, float volume = 1f)
        {
            AudioClip clip = PickClip(soundName);
            if (IsMuted || clip == null) return;
            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            voice.clip = clip;
            voice.volume = volume * Volume;
            voice.pitch = Random.Range(0.97f, 1.03f); // hep birebir aynı ses duyulmasın
            voice.Play();
        }

        /// <summary>Durdurulana kadar döner. Zaten dönüyorsa bir şey yapmaz.</summary>
        public void StartLoop(string soundName, float volume)
        {
            if (!loops.TryGetValue(soundName, out AudioSource source)) loops[soundName] = source = CreateSource();
            if (source.isPlaying) return;
            source.clip = PickClip(soundName);
            if (source.clip == null) return;
            source.loop = true;
            source.volume = volume * Volume;
            source.mute = IsMuted;
            source.Play();
        }

        public void StopLoop(string soundName)
        {
            if (loops.TryGetValue(soundName, out AudioSource source)) source.Stop();
        }

        public void ToggleMuted()
        {
            IsMuted = !IsMuted;
            foreach (AudioSource source in loops.Values) source.mute = IsMuted;
            PlayerPrefs.SetInt(MutedKey, IsMuted ? 1 : 0);
        }

        /// <summary>Dönen sesler yeni seviyeyi bir sonraki başlayışta alır.</summary>
        public void ChangeVolume(float change)
        {
            Volume = Mathf.Clamp01(Volume + change);
            PlayerPrefs.SetFloat(VolumeKey, Volume);
        }
    }
}
