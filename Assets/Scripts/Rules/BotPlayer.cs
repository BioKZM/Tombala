using System;
using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>
    /// Tek kişilik denemeler için basit bot. İnsan gibi gecikir, arada bir sayıyı gözden kaçırır, kartlarını rastgele oynar.
    /// Host'un içinde çalışır ve herkes gibi komut yollar, hakemden ayrıcalık görmez.
    /// </summary>
    public sealed class BotPlayer
    {
        const float SecondsBetweenThoughts = 0.7f;
        const double NoticeNumberChance = 0.45; // her düşünüşte; çoğu taş bir iki saniyede alınır
        const double ClaimChance = 0.45;
        const double PlayCardChance = 0.06;
        const double HardToSeeChance = 0.16;   // siste, karanlıkta ya da dayı bilmece sorarken
        const double FinishTaskChance = 0.18;
        const double CleanTaskChance = 0.7;
        const double ForgetStoneChance = 0.04; // düşen taşı yanlış sayıya koyma
        const double GreetChance = 0.4;

        readonly TombalaMatch match;
        readonly string playerId;
        readonly Random random;
        float secondsToNextThought;
        bool hasClaimedFirstRow, hasClaimedSecondRow;

        public BotPlayer(TombalaMatch match, string playerId, Random random)
        {
            this.match = match;
            this.playerId = playerId;
            this.random = random;
            match.FindPlayer(playerId).IsPlayedByBot = true;
            secondsToNextThought = (float)random.NextDouble() * SecondsBetweenThoughts; // hepsi aynı anda basmasın
        }

        public void Tick(float deltaSeconds)
        {
            secondsToNextThought -= deltaSeconds;
            if (secondsToNextThought > 0f) return;
            secondsToNextThought = SecondsBetweenThoughts;
            Think();
        }

        void Think()
        {
            MatchPlayer self = match.FindPlayer(playerId);
            if (match.Phase == MatchPhase.Finished || self.IsLocked) return;
            if (match.Phase == MatchPhase.PickingTickets) return; // insanlar seçsin, kalanlardan biri ona verilir
            if (match.ActiveEvent == HouseEventType.TableShake) { PutBackOneStone(self); return; }
            if (match.Phase != MatchPhase.Drawing) return;
            if (IsTaskEvent && !self.IsEventTaskDone)
            {
                // kedi ya da çay kartın üstünde: önce ondan kurtulmaya çalışır
                if (Chance(FinishTaskChance)) Send(new PlayerCommand { type = CommandType.FinishEventTask, number = Chance(CleanTaskChance) ? 1 : 0 });
                return;
            }

            if (match.ActiveEvent == HouseEventType.Greeting && Chance(GreetChance) && GreetSomeone(self)) return;
            if (self.ScatteredNumbers.Count > 0 && Chance(HardToSeeChance)) PutBackOneStone(self);
            if (self.DrawChoices.Count > 0) ChooseDrawNumber(self);
            else TakeOpenStone(self);
            ClaimIfReady(self);
            if (self.Hand.Count > 0 && Chance(PlayCardChance)) PlayRandomCard(self);
        }

        bool IsTaskEvent => match.ActiveEvent == HouseEventType.Cat || match.ActiveEvent == HouseEventType.Tea;
        bool IsHardToSee => match.ActiveEvent == HouseEventType.PowerCut || match.ActiveEvent == HouseEventType.UncleDraws;

        bool GreetSomeone(MatchPlayer self)
        {
            foreach (MatchPlayer other in match.Players)
            {
                if (other == self || self.GreetedPlayerIds.Contains(other.PlayerId)) continue;
                Send(new PlayerCommand { type = CommandType.GreetPlayer, targetPlayerId = other.PlayerId });
                return true;
            }
            return false;
        }

        void PutBackOneStone(MatchPlayer self)
        {
            if (self.ScatteredNumbers.Count == 0) return;
            int number = 0;
            if (Chance(ForgetStoneChance)) number = Array.Find(self.Ticket.Cells, cell => cell != 0 && self.Needs(cell) && !self.ScatteredNumbers.Contains(cell));
            if (number == 0) foreach (int scattered in self.ScatteredNumbers) { number = scattered; break; }
            Send(new PlayerCommand { type = CommandType.MarkNumber, number = number });
        }

        void ChooseDrawNumber(MatchPlayer self)
        {
            int number = self.DrawChoices.Find(choice => self.Ticket.Contains(choice) && !self.MarkedNumbers.Contains(choice));
            Send(new PlayerCommand { type = CommandType.ChooseDrawNumber, number = number != 0 ? number : self.DrawChoices[0] });
        }

        void TakeOpenStone(MatchPlayer self)
        {
            foreach (int number in match.OpenStones)
            {
                if (!self.CanTake(number)) continue;
                if (Chance(IsHardToSee || self.IsFogged ? HardToSeeChance : NoticeNumberChance)) Send(new PlayerCommand { type = CommandType.MarkNumber, number = number });
                return; // her bakışta tek taş
            }
        }

        void ClaimIfReady(MatchPlayer self)
        {
            if (!Chance(ClaimChance)) return;
            int completedRows = self.CompletedRowCount;
            if (self.HasFullTicket) Send(new PlayerCommand { type = CommandType.ClaimTombala });
            else if (completedRows >= 2 && !hasClaimedSecondRow) { hasClaimedFirstRow = hasClaimedSecondRow = true; Send(new PlayerCommand { type = CommandType.ClaimCinko }); }
            else if (completedRows >= 1 && !hasClaimedFirstRow) { hasClaimedFirstRow = true; Send(new PlayerCommand { type = CommandType.ClaimCinko }); }
        }

        void PlayRandomCard(MatchPlayer self)
        {
            int cardIndex = random.Next(self.Hand.Count);
            PowerCardType card = self.Hand[cardIndex];
            var command = new PlayerCommand { type = CommandType.PlayCard, cardIndex = cardIndex };
            if (PowerCards.NeedsTarget(card))
            {
                var rivals = new List<MatchPlayer>(match.Players);
                rivals.Remove(self);
                if (rivals.Count == 0) return;
                command.targetPlayerId = rivals[random.Next(rivals.Count)].PlayerId;
            }
            else if (PowerCards.NeedsOwnNumber(card))
            {
                List<int> openNumbers = new List<int>(self.Ticket.Cells).FindAll(number => number != 0 && !self.MarkedNumbers.Contains(number));
                if (openNumbers.Count == 0) return;
                command.number = openNumbers[random.Next(openNumbers.Count)];
            }
            Send(command);
        }

        bool Chance(double probability) => random.NextDouble() < probability;
        void Send(PlayerCommand command) => match.Handle(playerId, command);
    }
}
