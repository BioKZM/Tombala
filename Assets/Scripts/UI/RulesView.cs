using System;
using System.Collections.Generic;
using Tombala.Audio;
using Tombala.Rules;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>
    /// Lobiden oyuna geçerken çıkan yükleme ekranı. İlk sayfa kuralları, ikinci sayfa özel kartları anlatır.
    /// Oyuncu iki sayfayı da bir tuşla geçer, sonra herkes geçene kadar bekler.
    /// </summary>
    public sealed class RulesView
    {
        /// <summary>
        /// Oyun aslında anında hazırdır. Ekran bir göz atacak kadar dursun ve geçiş kopuk görünmesin diye
        /// yükleme taşları en az bu kadar sürede dizilir.
        /// </summary>
        const long LoadingMilliseconds = 4000;
        const long PaperSpacingMilliseconds = 140, FirstPaperMilliseconds = 60, PromptBlinkMilliseconds = 700;
        const long PageTurnMilliseconds = 500; // ilk sayfayı geçen basış ikinciyi de geçmesin
        const string AwayClass = "rule--away", DimClass = "rules__prompt--dim", LoadedStoneClass = "loading__stone--in";

        enum Step { Closed, Loading, Rules, Cards, Waiting }

        static readonly PowerCardType[] ExplainedCards = PowerCards.All;

        /// <summary>Oyuncu bütün sayfaları geçti.</summary>
        public event Action Confirmed;

        readonly VisualElement root, rulesPage, cardsPage, loadingRow;
        readonly VisualElement[] houseEventPapers;
        readonly List<VisualElement> loadingStones;
        readonly Label prompt;
        readonly GameSounds sounds;
        Step step = Step.Closed;
        bool acceptsInput, hasCardsPage;

        /// <summary>Her açılışta ve sayfada artar: önceki sayfadan kalan zamanlı işler yenisine karışmaz.</summary>
        int pageNumber;

        public RulesView(VisualElement root, GameSounds sounds)
        {
            this.root = root;
            this.sounds = sounds;
            rulesPage = root.Q("RulesPage");
            cardsPage = root.Q("CardsPage");
            loadingRow = root.Q("LoadingStones");
            loadingStones = root.Query<VisualElement>(className: "loading__stone").ToList();
            houseEventPapers = new[] { root.Q("Rule4"), root.Q("Rule5") };
            prompt = root.Q<Label>("RulesPrompt");
            WriteCardTexts();
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(keyEvent => GoToNextPage());
            root.RegisterCallback<PointerDownEvent>(pointerEvent => GoToNextPage());
            root.schedule.Execute(BlinkPrompt).Every(PromptBlinkMilliseconds);
        }

        public bool IsOpen => step != Step.Closed;

        /// <summary>Oyuncu bütün sayfaları geçti ve beklenen kimse kalmadı.</summary>
        public bool CanClose(MatchSnapshot snapshot) => step == Step.Waiting && snapshot.readingPlayerCount == 0;

        public void Open(MatchSnapshot snapshot)
        {
            step = Step.Loading;
            hasCardsPage = snapshot.houseEventsEnabled; // klasik oyunda olay da özel kart da yok
            root.style.display = DisplayStyle.Flex;
            root.EnableInClassList("rules--classic", !hasCardsPage);
            foreach (VisualElement paper in houseEventPapers) SetVisible(paper, hasCardsPage);
            ShowPage(rulesPage, LoadingMilliseconds);
            StartLoading();
            RefreshPrompt(snapshot);
        }

        public void Close()
        {
            step = Step.Closed;
            pageNumber++;
            root.style.display = DisplayStyle.None;
        }

        public void Refresh(MatchSnapshot snapshot) => RefreshPrompt(snapshot);

        void WriteCardTexts()
        {
            for (int index = 0; index < ExplainedCards.Length; index++)
            {
                VisualElement paper = root.Q("CardInfo" + index);
                paper.Q<Label>(className: "rule__title").text = GameTexts.CardName(ExplainedCards[index]);
                paper.Q<Label>(className: "rule__text").text = GameTexts.CardDescription(ExplainedCards[index]) + ".";
            }
        }

        // ---------------------------------------------------------------- Sayfalar

        void ShowPage(VisualElement page, long millisecondsBeforeInput)
        {
            int shownPage = ++pageNumber;
            acceptsInput = false;
            SetVisible(rulesPage, page == rulesPage);
            SetVisible(cardsPage, page == cardsPage);
            List<VisualElement> papers = page.Query<VisualElement>(className: "rule").ToList();
            for (int index = 0; index < papers.Count; index++) DealPaper(papers[index], index, shownPage);
            root.schedule.Execute(() =>
            {
                if (shownPage != pageNumber) return;
                if (step == Step.Loading) step = Step.Rules;
                acceptsInput = true;
                root.Focus();
            }).StartingIn(millisecondsBeforeInput);
        }

        void DealPaper(VisualElement paper, int index, int shownPage)
        {
            paper.AddToClassList(AwayClass);
            paper.schedule.Execute(() =>
            {
                if (shownPage != pageNumber) return;
                paper.RemoveFromClassList(AwayClass);
                if (paper.resolvedStyle.display != DisplayStyle.None) sounds.Play(SoundNames.TicketDeal);
            }).StartingIn(FirstPaperMilliseconds + index * PaperSpacingMilliseconds);
        }

        void StartLoading()
        {
            int shownPage = pageNumber;
            foreach (VisualElement stone in loadingStones) stone.RemoveFromClassList(LoadedStoneClass);
            for (int index = 0; index < loadingStones.Count; index++)
            {
                VisualElement stone = loadingStones[index];
                loadingRow.schedule.Execute(() =>
                {
                    if (shownPage == pageNumber) stone.AddToClassList(LoadedStoneClass);
                }).StartingIn(LoadingMilliseconds * (index + 1) / (loadingStones.Count + 1));
            }
        }

        void GoToNextPage()
        {
            if (!acceptsInput) return;
            if (step == Step.Rules && hasCardsPage)
            {
                step = Step.Cards;
                sounds.Play(SoundNames.TicketPreview);
                ShowPage(cardsPage, PageTurnMilliseconds);
                return;
            }
            acceptsInput = false;
            step = Step.Waiting;
            sounds.Play(SoundNames.Button);
            Confirmed?.Invoke();
        }

        // ---------------------------------------------------------------- Alt satır

        void RefreshPrompt(MatchSnapshot snapshot)
        {
            SetVisible(loadingRow, step == Step.Loading);
            SetVisible(prompt, step != Step.Loading);
            int othersReading = snapshot.readingPlayerCount - (snapshot.isLocalPlayerReading ? 1 : 0);
            if (step != Step.Waiting) prompt.text = "Geçmek için bir tuşa bas";
            else prompt.text = othersReading > 0 ? othersReading + " kişi bekleniyor" : "Başlıyor";
        }

        void BlinkPrompt()
        {
            if (IsOpen) prompt.ToggleInClassList(DimClass);
        }

        static void SetVisible(VisualElement element, bool isVisible) => element.style.display = isVisible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
