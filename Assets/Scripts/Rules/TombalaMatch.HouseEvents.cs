using System;
using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>
    /// Hakemin olaylarla ilgili kısmı. Akış: bir avuç çekilirken haber verilir -> avuç bitince olay başlar -> biter.
    /// Kedi, çay ve sallantıda hatasız bitirenlerin ilk yarısı özel kart kazanır, tebrikleşmede tebrik eden herkes. Elektrik kesintisi ve dayı kart vermez.
    /// </summary>
    public sealed partial class TombalaMatch
    {
        static readonly HouseEventType[] RandomEvents =
        {
            HouseEventType.TableShake, HouseEventType.PowerCut, HouseEventType.Cat, HouseEventType.Tea, HouseEventType.Greeting
        };

        readonly Func<DateTime> readClock;

        /// <summary>Aynı olay üst üste gelmesin diye hepsi bir torbadan sırayla çekilir, bitince torba yeniden dolar.</summary>
        readonly List<HouseEventType> eventBag = new List<HouseEventType>();

        /// <summary>Bu elde hangi avuçta ne olacağı. Sırası gelen avuçtan bir önceki avuçta haber verilir.</summary>
        readonly Dictionary<int, HouseEventType> eventPlan = new Dictionary<int, HouseEventType>();

        HouseEventType announcedEvent;
        HouseEventType activeEvent;
        bool isMidnightHandled, hadPowerCut;
        int eventHandfulsLeft;
        float secondsSinceEventStart;
        int eventCardsGiven;

        bool IsActiveEventOver => activeEvent != HouseEventType.None && eventHandfulsLeft <= 0;

        /// <summary>Kedi kalkmadan, çay kaldırılmadan karta taş konmaz.</summary>
        bool IsTicketCovered(MatchPlayer player) => IsTaskEvent && !player.IsEventTaskDone;
        bool IsTaskEvent => activeEvent == HouseEventType.Cat || activeEvent == HouseEventType.Tea;

        // ---------------------------------------------------------------- Plan

        /// <summary>Dayının çekeceği avuçlar baştan seçilir. Kalanlara, arada sakin birer avuç kalacak şekilde öbür olaylar dağılır.</summary>
        void PlanEvents()
        {
            if (!settings.houseEventsEnabled) return;
            const int firstPossibleHandful = 2; // ilk avuç hep sakin
            List<int> handfuls = TombalaTicket.CreateRange(firstPossibleHandful, Math.Max(1, ExpectedHandfulCount - firstPossibleHandful + 1));
            int uncleCount = Math.Min(handfuls.Count, random.Next(settings.minUncleHandfuls, settings.maxUncleHandfuls + 1));
            for (int count = 0; count < uncleCount; count++) eventPlan[TombalaTicket.TakeRandom(handfuls, random)] = HouseEventType.UncleDraws;

            bool wasLastCalm = true;
            int lastPlannedHandful = 4 * ExpectedHandfulCount; // el uzarsa da olaysız kalmasın
            for (int handful = firstPossibleHandful; handful <= lastPlannedHandful; handful++)
            {
                if (eventPlan.ContainsKey(handful)) { wasLastCalm = true; continue; }
                if (wasLastCalm) eventPlan[handful] = TakeRandomEvent();
                wasLastCalm = !wasLastCalm;
            }
        }

        /// <summary>El genelde bohçadaki taşların onda dokuzu çekilince biter.</summary>
        int ExpectedHandfulCount => (int)(numberBag.Count * 0.9 / (1 - settings.blankStoneChance) / MatchSettings.StonesPerHandful);

        /// <summary>Elektrik bir elde en fazla bir kez kesilir.</summary>
        HouseEventType TakeRandomEvent()
        {
            if (eventBag.Count == 0)
            {
                eventBag.AddRange(RandomEvents);
                if (hadPowerCut) eventBag.Remove(HouseEventType.PowerCut);
            }
            HouseEventType houseEvent = TombalaTicket.TakeRandom(eventBag, random);
            if (houseEvent == HouseEventType.PowerCut) hadPowerCut = true;
            return houseEvent;
        }

        void AnnounceEventOfNextHandful()
        {
            if (!eventPlan.TryGetValue(handfulCount + 1, out HouseEventType houseEvent)) return;
            announcedEvent = houseEvent;
            Raise(new MatchEvent { type = MatchEventType.EventAnnounced, houseEvent = announcedEvent });
        }

        // ---------------------------------------------------------------- Akış

        void StartHouseEvent(HouseEventType houseEvent)
        {
            activeEvent = houseEvent;
            announcedEvent = HouseEventType.None;
            eventCardsGiven = 0;
            secondsSinceEventStart = 0f;
            foreach (MatchPlayer player in players)
            {
                player.IsEventTaskDone = false;
                player.HasEventMistake = false;
                player.GreetedPlayerIds.Clear();
            }

            switch (houseEvent)
            {
                case HouseEventType.TableShake:
                    ScatterSomeStones();
                    PauseDrawing(settings.shakeSeconds);
                    break;
                case HouseEventType.Midnight:
                    PauseDrawing(settings.midnightCountdownSeconds);
                    break;
                default:
                    eventHandfulsLeft = 1;
                    StartDrawing(settings.secondsAfterEventStart);
                    break;
            }
            Raise(new MatchEvent { type = MatchEventType.EventStarted, houseEvent = houseEvent });
        }

        void PauseDrawing(float seconds)
        {
            eventHandfulsLeft = 0; // süre dolunca olay biter
            phase = MatchPhase.EventPause;
            StartStep(seconds);
        }

        void EndHouseEvent()
        {
            HouseEventType endedEvent = activeEvent;
            if (endedEvent == HouseEventType.Midnight)
                foreach (MatchPlayer player in players) player.RoundScoreMultiplier = 2;
            if (endedEvent == HouseEventType.Greeting) PunishRudePlayers();
            if (endedEvent == HouseEventType.TableShake)
                foreach (MatchPlayer player in players) ReturnFallenStonesToBag(player);

            activeEvent = HouseEventType.None;
            phase = MatchPhase.Drawing;
            Raise(new MatchEvent { type = MatchEventType.EventEnded, houseEvent = endedEvent });
        }

        // ---------------------------------------------------------------- Yarışlar

        /// <summary>Kedi ve çay oyuncunun ekranında oynanır, bitince buraya haber gelir.</summary>
        void FinishEventTask(MatchPlayer player, bool isClean)
        {
            if (!IsTaskEvent || player.IsEventTaskDone || secondsSinceEventStart < settings.minEventTaskSeconds) return;
            if (!isClean) player.HasEventMistake = true;
            CompleteEventTask(player);
            if (!isClean && activeEvent == HouseEventType.Cat) DropOneStone(player);
        }

        void UpdateEventRaceAfterMark(MatchPlayer player)
        {
            if (player.IsEventTaskDone) return;
            if (activeEvent == HouseEventType.TableShake)
            {
                if (player.ScatteredNumbers.Count > 0) return;
                CompleteEventTask(player);
                if (players.TrueForAll(other => other.IsEventTaskDone)) secondsToNextStep = Math.Min(secondsToNextStep, 1f); // herkes bitirdiyse beklemeyelim
            }
        }

        void CompleteEventTask(MatchPlayer player)
        {
            player.IsEventTaskDone = true;
            EventLossReason lossReason = FindLossReason(player);
            if (lossReason != EventLossReason.None)
            {
                Raise(new MatchEvent { type = MatchEventType.EventLost, playerId = player.PlayerId, houseEvent = activeEvent, number = (int)lossReason }, player.PlayerId);
                return;
            }
            eventCardsGiven++;
            PowerCardType card = DealCard(player);
            if (card == PowerCardType.None) player.RoundScore++; // eli dolu: kart yerine puan
            Raise(new MatchEvent { type = MatchEventType.EventWon, playerId = player.PlayerId, houseEvent = activeEvent, card = card });
        }

        EventLossReason FindLossReason(MatchPlayer player)
        {
            if (activeEvent == HouseEventType.Greeting) return EventLossReason.None; // tebrik eden herkese hediye
            if (player.HasEventMistake) return EventLossReason.Mistake;
            if (player.IsFogged) return EventLossReason.Fogged;
            return eventCardsGiven >= settings.EventCardCount(players.Count) ? EventLossReason.TooLate : EventLossReason.None;
        }

        /// <summary>Oyuncuya ağırlığına göre rastgele bir özel kart verir. Eli doluysa vermez, None döner.</summary>
        PowerCardType DealCard(MatchPlayer player)
        {
            if (player.Hand.Count >= settings.maxHandSize) return PowerCardType.None;
            var candidates = new List<PowerCardType>();
            foreach (PowerCardType candidate in PowerCards.All)
            {
                bool isSecondShield = candidate == PowerCardType.Shield && (player.HasShield || player.Hand.Contains(PowerCardType.Shield));
                if (isSecondShield) continue;
                for (int count = 0; count < PowerCards.DealWeight(candidate); count++) candidates.Add(candidate);
            }
            PowerCardType card = candidates[random.Next(candidates.Count)];
            player.Hand.Add(card);
            return card;
        }

        // ---------------------------------------------------------------- Düşen taşlar

        /// <summary>Kızan kedi giderken bir taşı düşürür. Oyuncu yerini zamanında bulamazsa taş bohçaya döner.</summary>
        void DropOneStone(MatchPlayer player)
        {
            if (player.MarkedNumbers.Count == 0) return;
            int number = TombalaTicket.TakeRandom(new List<int>(player.MarkedNumbers), random);
            player.MarkedNumbers.Remove(number);
            player.ScatteredNumbers.Add(number);
            player.FallenSecondsLeft = settings.fallenStoneSeconds;
            Raise(new MatchEvent { type = MatchEventType.StoneFell, playerId = player.PlayerId }, player.PlayerId);
        }

        void TickFallenStone(MatchPlayer player, float deltaSeconds)
        {
            if (player.FallenSecondsLeft <= 0f) return;
            player.FallenSecondsLeft -= deltaSeconds;
            if (player.ScatteredNumbers.Count == 0) player.FallenSecondsLeft = 0f; // buldu
            if (player.FallenSecondsLeft > 0f) return;
            player.FallenSecondsLeft = 0f;
            ReturnFallenStonesToBag(player);
        }

        void ReturnFallenStonesToBag(MatchPlayer player)
        {
            foreach (int number in player.ScatteredNumbers)
            {
                SendBackToBag(player, number);
                Raise(new MatchEvent { type = MatchEventType.StoneLost, targetPlayerId = player.PlayerId, number = number }, player.PlayerId);
            }
            player.ScatteredNumbers.Clear();
        }

        /// <summary>Herkesin taşlarının bir kısmı düşer: kartında çok taş olanın çok, az olanın az.</summary>
        void ScatterSomeStones()
        {
            foreach (MatchPlayer player in players)
            {
                player.FallenSecondsLeft = 0f; // kedinin düşürdüğü de sallantının süresine katılır
                var stones = new List<int>(player.MarkedNumbers);
                int dropCount = (int)Math.Ceiling(stones.Count * settings.shakeDropShare);
                for (int count = 0; count < dropCount; count++)
                {
                    int number = TombalaTicket.TakeRandom(stones, random);
                    player.MarkedNumbers.Remove(number);
                    player.ScatteredNumbers.Add(number);
                }
                player.IsEventTaskDone = player.ScatteredNumbers.Count == 0;
            }
        }

        // ---------------------------------------------------------------- Tebrikleşme

        void Greet(MatchPlayer player, string targetPlayerId)
        {
            bool canGreet = activeEvent == HouseEventType.Greeting && targetPlayerId != player.PlayerId && FindPlayer(targetPlayerId) != null;
            if (!canGreet || !player.GreetedPlayerIds.Add(targetPlayerId)) return;
            Raise(new MatchEvent { type = MatchEventType.PlayerGreeted, playerId = player.PlayerId, targetPlayerId = targetPlayerId }, targetPlayerId);
            if (player.GreetedPlayerIds.Count == players.Count - 1) CompleteEventTask(player);
        }

        /// <summary>Atladığı kişi oranında taş kaybeder: en az 1, en çok 4.</summary>
        void PunishRudePlayers()
        {
            foreach (MatchPlayer player in players)
            {
                int skippedCount = players.Count - 1 - player.GreetedPlayerIds.Count;
                if (skippedCount <= 0 || player.MarkedNumbers.Count == 0) continue;
                double share = settings.greetingLossShare * skippedCount / (players.Count - 1);
                int lossCount = Math.Max(1, Math.Min(settings.maxGreetingLoss, (int)Math.Ceiling(player.MarkedNumbers.Count * share)));
                var stones = new List<int>(player.MarkedNumbers);
                for (int count = 0; count < lossCount; count++)
                {
                    int number = TombalaTicket.TakeRandom(stones, random);
                    player.MarkedNumbers.Remove(number);
                    PutBackInBag(number);
                }
                Raise(new MatchEvent { type = MatchEventType.GreetingMissed, playerId = player.PlayerId, number = lossCount }, player.PlayerId);
            }
        }

        // ---------------------------------------------------------------- Gece yarısı

        double SecondsToNewYear
        {
            get
            {
                DateTime now = readClock();
                return (new DateTime(now.Year + 1, 1, 1) - now).TotalSeconds;
            }
        }

        /// <summary>El sürerken yılın son on saniyesine girildiyse her şey durur, geri sayım başlar.</summary>
        bool TryStartMidnightCountdown()
        {
            if (isMidnightHandled) return false;
            double secondsToNewYear = SecondsToNewYear;
            if (secondsToNewYear > settings.midnightCountdownSeconds) return false;

            isMidnightHandled = true;
            if (openStones.Count > 0) EmptyTheTable(); // kimse ceza yemeden geri konur
            if (activeEvent != HouseEventType.None) CancelActiveEvent();
            StartHouseEvent(HouseEventType.Midnight);
            StartStep((float)secondsToNewYear); // tam 00:00'da bitsin
            return true;
        }

        void CancelActiveEvent()
        {
            foreach (MatchPlayer player in players)
            {
                player.MarkedNumbers.UnionWith(player.ScatteredNumbers); // yarım kalan sallantı kimseyi yakmasın
                player.ScatteredNumbers.Clear();
                foreach (MatchPlayer other in players) player.GreetedPlayerIds.Add(other.PlayerId); // yarım kalan tebrikleşme de
            }
            EndHouseEvent();
        }
    }
}
