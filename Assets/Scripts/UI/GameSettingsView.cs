using System;
using Tombala.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Oyun içindeki ayarlar kağıdı: ses seviyesi, sesi kapatma, masadan kalkma. Kağıdın dışına basınca kapanır.</summary>
    public sealed class GameSettingsView
    {
        const float VolumeStep = 0.1f;

        public event Action LeaveRequested;

        readonly VisualElement overlay;
        readonly Label volumeLabel, muteLabel;
        readonly GameSounds sounds;

        public GameSettingsView(VisualElement overlay, Button openButton, GameSounds sounds)
        {
            this.overlay = overlay;
            this.sounds = sounds;
            volumeLabel = overlay.Q<Label>("VolumeLabel");
            var muteButton = overlay.Q<Button>("MuteButton");
            muteLabel = muteButton.Q<Label>();

            openButton.clicked += Open;
            muteButton.clicked += () => Change(sounds.ToggleMuted);
            overlay.Q<Button>("VolumeDown").clicked += () => Change(() => sounds.ChangeVolume(-VolumeStep));
            overlay.Q<Button>("VolumeUp").clicked += () => Change(() => sounds.ChangeVolume(VolumeStep));
            overlay.Q<Button>("LeaveButton").clicked += () => LeaveRequested?.Invoke();
            overlay.RegisterCallback<ClickEvent>(clickEvent => { if (clickEvent.target == overlay) Close(); });
        }

        public void Close() => overlay.style.display = DisplayStyle.None;

        void Open()
        {
            overlay.style.display = DisplayStyle.Flex;
            sounds.Play(SoundNames.SettingsOpen);
            Refresh();
        }

        void Change(Action change)
        {
            change();
            Refresh();
        }

        void Refresh()
        {
            volumeLabel.text = "%" + Mathf.RoundToInt(sounds.Volume * 100f);
            muteLabel.text = sounds.IsMuted ? "sesi aç" : "sesi kapat";
        }
    }
}
