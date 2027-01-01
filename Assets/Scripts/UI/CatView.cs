using System;
using System.Collections.Generic;
using Tombala.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>
    /// Kartın üstüne yatan kedi. İmleç üstünde yavaşça gezdirilince (basılı ya da basılı değil) okşanır, kalpler dolunca kalkıp gider.
    /// Hızlı okşanırsa huylanır; daha da hızlanırsa ya da dürtülürse kızıp gider, giderken bir taş düşürür.
    /// </summary>
    public sealed class CatView
    {
        const float StrokePixelsNeeded = 1800f, UneasyPixelsPerSecond = 1500f, AngryPixelsPerSecond = 2600f, SpeedSmoothing = 0.25f;
        const float RoughPixelsToAnger = 700f; // imleç üstünden hızla geçip gitti diye kızmasın
        const long AngryMilliseconds = 900, PurrMilliseconds = 260;
        const int PokesToAnger = 4;
        const long PokeMilliseconds = 1500; // bu kadar süre içindeki dürtmeler birikir
        const float PurrVolume = 0.7f;
        static readonly Vector2[] RestingPlaces = { new Vector2(465, 564), new Vector2(780, 594), new Vector2(1110, 554) };

        /// <summary>Kedi kalktı. Değer: güzelce okşandıysa true, kızıp gittiyse false.</summary>
        public event Action<bool> Left;

        readonly VisualElement root;
        readonly GameSounds sounds;
        readonly IVisualElementScheduledItem stopPurring;
        readonly HandHintView hint;
        readonly List<VisualElement> hearts;
        long firstPokeTime;
        int pokeCount;
        float strokedPixels;
        float speed, roughPixels;
        long lastMoveTime;
        bool isResting, isAngry;

        public CatView(VisualElement root, GameSounds sounds)
        {
            this.root = root;
            this.sounds = sounds;
            hint = new HandHintView(root.Q("CatHint"));
            hearts = root.Query<VisualElement>(className: "heart").ToList();
            root.RegisterCallback<PointerMoveEvent>(OnPointerMoved);
            root.RegisterCallback<PointerDownEvent>(pointerEvent => Poke(pointerEvent.timestamp));
            root.AddToClassList("cat--away");
            root.pickingMode = PickingMode.Ignore;
            stopPurring = root.schedule.Execute(StopPurring);
            stopPurring.Pause();
        }

        void StopPurring()
        {
            root.RemoveFromClassList("cat--purring");
            sounds.StopLoop(SoundNames.CatPurr);
        }

        public void Arrive()
        {
            Vector2 place = RestingPlaces[UnityEngine.Random.Range(0, RestingPlaces.Length)];
            root.style.left = place.x;
            root.style.top = place.y;
            pokeCount = 0;
            SetStroked(0f);
            hint.SetVisible(true);
            speed = roughPixels = 0f;
            isAngry = false;
            isResting = true;
            root.pickingMode = PickingMode.Position;
            root.RemoveFromClassList("cat--angry");
            root.RemoveFromClassList("cat--away");
            sounds.Play(SoundNames.CatArrive);
        }

        /// <summary>Olay bittiyse kedi okşanmadan da gider.</summary>
        public void GoAway()
        {
            sounds.StopLoop(SoundNames.CatPurr);
            isResting = isAngry = false;
            root.RemoveFromClassList("cat--uneasy");
            hint.SetVisible(false);
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("cat--away");
        }

        void OnPointerMoved(PointerMoveEvent pointerEvent)
        {
            if (!isResting || isAngry) return;
            hint.SetVisible(false);
            float movedPixels = ((Vector2)pointerEvent.deltaPosition).magnitude;
            float seconds = Mathf.Clamp((pointerEvent.timestamp - lastMoveTime) / 1000f, 0.004f, 0.1f);
            lastMoveTime = pointerEvent.timestamp;
            speed = Mathf.Lerp(speed, movedPixels / seconds, SpeedSmoothing);
            root.EnableInClassList("cat--uneasy", speed > UneasyPixelsPerSecond);
            roughPixels = speed > AngryPixelsPerSecond ? roughPixels + movedPixels : 0f;
            if (roughPixels > RoughPixelsToAnger) { GetAngry(); return; }
            SetStroked(strokedPixels + movedPixels);
            root.AddToClassList("cat--purring");
            sounds.StartLoop(SoundNames.CatPurr, PurrVolume);
            stopPurring.ExecuteLater(PurrMilliseconds);
            if (strokedPixels < StrokePixelsNeeded) return;
            GoAway();
            sounds.Play(SoundNames.CatLeave);
            Left?.Invoke(true);
        }

        void SetStroked(float pixels)
        {
            strokedPixels = pixels;
            for (int index = 0; index < hearts.Count; index++)
                hearts[index].EnableInClassList("heart--on", strokedPixels >= StrokePixelsNeeded * (index + 1) / (hearts.Count + 1));
        }

        /// <summary>Tek tük tıklama sorun değil: okşamak için basılı tutan da var. Arka arkaya dürtmek kızdırır.</summary>
        void Poke(long time)
        {
            if (time - firstPokeTime > PokeMilliseconds)
            {
                firstPokeTime = time;
                pokeCount = 0;
            }
            pokeCount++;
            if (pokeCount >= PokesToAnger) GetAngry();
        }

        void GetAngry()
        {
            if (!isResting || isAngry) return;
            isAngry = true;
            pokeCount = 0;
            SetStroked(0f);
            StopPurring();
            sounds.Play(SoundNames.CatAngry);
            root.RemoveFromClassList("cat--uneasy");
            root.AddToClassList("cat--angry");
            root.schedule.Execute(() =>
            {
                if (!isAngry) return; // bu arada olay bitti
                GoAway();
                Left?.Invoke(false);
            }).StartingIn(AngryMilliseconds);
        }
    }
}
