using System;
using System.Collections.Generic;
using Tombala.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>
    /// Avuçtan okunan taşlar. En yenisi çantanın yanında büyük durur, eskiler küçülüp kararır ve sağa kayar.
    /// Avucun son taşı da çıkınca hepsi aynı boy ve renkte yan yana dizilir.
    /// Taşı dayı çektiyse altındaki kağıtta bilmecesi yazar.
    /// Avuç bitince taşı isteyen kaldıysa taş çantaya döner, kalmadıysa kartlara doğru gider.
    /// </summary>
    public sealed class DrawnStonesView
    {
        /// <summary>Taşların dizilişi: en yeninin ve eskilerin yeri (UXML'deki yerine göre) ve büyüklüğü.</summary>
        readonly struct Arrangement
        {
            public readonly float NewestTop, NewestScale, OldTop, OldScale, FirstOldLeft, OldSpacing;

            public Arrangement(float newestTop, float newestScale, float oldTop, float oldScale, float firstOldLeft, float oldSpacing)
            {
                NewestTop = newestTop; NewestScale = newestScale;
                OldTop = oldTop; OldScale = oldScale;
                FirstOldLeft = firstOldLeft; OldSpacing = oldSpacing;
            }

            public float LeftOf(int newerStoneCount) => newerStoneCount == 0 ? 0f : FirstOldLeft + (newerStoneCount - 1) * OldSpacing;
        }

        static readonly Arrangement Normal = new Arrangement(0f, 1f, 34f, 0.64f, 225f, 158f);
        static readonly Arrangement WithRiddles = new Arrangement(-31f, 0.8f, -4f, 0.58f, 190f, 155f); // altına kağıt sığsın diye küçük
        static readonly Arrangement AllOpen = new Arrangement(26f, 0.8f, 26f, 0.8f, 192f, 192f);
        static readonly Arrangement AllOpenWithRiddles = new Arrangement(-20f, 0.7f, -20f, 0.7f, 178f, 178f);
        const float NewestPaperScale = 1.2f, AllOpenPaperScale = 1.1f;
        static readonly Vector2 BagOffset = new Vector2(-306f, -60f);
        static readonly Vector2 TicketOffset = new Vector2(0f, 330f);
        const float HiddenScale = 0.3f;

        /// <summary>Oyuncu açık bir taşa bastı.</summary>
        public event Action<int> StoneClicked;

        readonly List<VisualElement> stones = new List<VisualElement>();
        readonly List<VisualElement> riddlePapers = new List<VisualElement>();
        readonly List<Label> labels = new List<Label>();
        int[] shownNumbers = new int[0];

        public DrawnStonesView(VisualElement root)
        {
            stones = root.Query<VisualElement>(className: "stone--drawn").ToList();
            riddlePapers = root.Query<VisualElement>(className: "riddle").ToList();
            for (int index = 0; index < stones.Count; index++)
            {
                int stoneIndex = index;
                labels.Add(stones[index].Q<Label>());
                stones[index].RegisterCallback<PointerDownEvent>(pointerEvent => OnStonePressed(stoneIndex));
            }
            Clear();
        }

        public void Show(MatchSnapshot snapshot)
        {
            int[] numbers = snapshot.openStones;
            if (numbers.Length == 0)
            {
                if (shownNumbers.Length > 0) RemoveAll(snapshot);
                return;
            }
            if (shownNumbers.Length == 0) Clear(); // önceki avuçtan karta gidenler de çantadan çıksın
            bool hasRiddles = Array.Exists(snapshot.riddles, riddle => !string.IsNullOrEmpty(riddle));
            Arrangement arrangement = snapshot.areAllStonesOpen ? (hasRiddles ? AllOpenWithRiddles : AllOpen) : (hasRiddles ? WithRiddles : Normal);
            for (int index = 0; index < stones.Count && index < numbers.Length; index++)
            {
                int newerStoneCount = numbers.Length - 1 - index;
                bool isNewest = newerStoneCount == 0;
                float left = arrangement.LeftOf(newerStoneCount);
                labels[index].text = StoneText.Of(numbers[index]);
                stones[index].RemoveFromClassList("stone--in-bag");
                stones[index].EnableInClassList("stone--old", !isNewest && !snapshot.areAllStonesOpen);
                stones[index].pickingMode = PickingMode.Position;
                Place(stones[index], new Vector2(left, isNewest ? arrangement.NewestTop : arrangement.OldTop), isNewest ? arrangement.NewestScale : arrangement.OldScale);
                if (hasRiddles) ShowRiddle(riddlePapers[index], snapshot.riddles[index], left, snapshot.areAllStonesOpen ? AllOpenPaperScale : isNewest ? NewestPaperScale : 1f);
            }
            shownNumbers = numbers;
        }

        /// <summary>Bütün taşlar çantada, hiçbiri görünmüyor.</summary>
        public void Clear()
        {
            shownNumbers = new int[0];
            foreach (VisualElement stone in stones) PutInBag(stone);
            HideRiddles();
        }

        void OnStonePressed(int stoneIndex)
        {
            bool isNumberKnown = stoneIndex < shownNumbers.Length && shownNumbers[stoneIndex] != 0; // bilmecenin cevabı karttan bulunur
            if (isNumberKnown) StoneClicked?.Invoke(shownNumbers[stoneIndex]);
        }

        static void ShowRiddle(VisualElement paper, string riddle, float left, float scale)
        {
            paper.Q<Label>().text = riddle;
            paper.RemoveFromClassList("riddle--hidden");
            Place(paper, new Vector2(left, 0f), scale);
        }

        void HideRiddles()
        {
            foreach (VisualElement paper in riddlePapers)
            {
                paper.AddToClassList("riddle--hidden");
                Place(paper, Vector2.zero, HiddenScale);
            }
        }

        void RemoveAll(MatchSnapshot snapshot)
        {
            HideRiddles();
            for (int index = 0; index < stones.Count && index < shownNumbers.Length; index++)
            {
                stones[index].pickingMode = PickingMode.Ignore;
                if (IsStillNeeded(shownNumbers[index], snapshot)) PutInBag(stones[index]);
                else
                {
                    stones[index].AddToClassList("stone--taken");
                    Place(stones[index], TicketOffset, HiddenScale);
                }
            }
            shownNumbers = new int[0];
        }

        static bool IsStillNeeded(int number, MatchSnapshot snapshot)
        {
            foreach (PlayerSummary player in snapshot.players)
            {
                int cell = number == 0 ? -1 : Array.IndexOf(player.ticketCells, number);
                if (cell >= 0 && !player.IsMarked(cell)) return true;
            }
            return false;
        }

        static void PutInBag(VisualElement stone)
        {
            stone.RemoveFromClassList("stone--taken");
            stone.RemoveFromClassList("stone--old");
            stone.pickingMode = PickingMode.Ignore;
            stone.AddToClassList("stone--in-bag");
            Place(stone, BagOffset, HiddenScale);
        }

        static void Place(VisualElement stone, Vector2 offset, float scale)
        {
            stone.style.translate = new Translate(offset.x, offset.y);
            stone.style.scale = new Scale(new Vector2(scale, scale));
        }
    }
}
