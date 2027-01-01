using System;
using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>
    /// Hakemin el başı kısmı: kağıtlar ortaya serilir, herkes rengine ya da sayılarına bakıp birini kapar.
    /// İlk basan alır. Süre bitince seçmeyenlere kalanlardan rastgele verilir; botlar da hep kalanlardan alır.
    /// </summary>
    public sealed partial class TombalaMatch
    {
        readonly List<TableTicket> tableTickets = new List<TableTicket>();
        readonly List<TombalaTicket> ticketsOnTable = new List<TombalaTicket>(); // tableTickets ile aynı sırada

        void LayTicketsOnTable()
        {
            int ticketCount = Math.Max(settings.ticketsOnTable, players.Count);
            List<int> colors = TombalaTicket.CreateRange(0, ticketCount);
            for (int index = 0; index < ticketCount; index++)
            {
                TombalaTicket ticket = TombalaTicket.CreateRandom(random, TombalaTicket.TakeRandom(colors, random));
                ticketsOnTable.Add(ticket);
                tableTickets.Add(new TableTicket { cells = ticket.Cells, color = ticket.ColorIndex });
            }
            phase = MatchPhase.PickingTickets;
            StartStep(settings.secondsToPickTicket);
        }

        void TickPicking(float deltaSeconds)
        {
            bool haveAllPeoplePicked = players.TrueForAll(player => player.HasTicket || player.IsPlayedByBot);
            if (haveAllPeoplePicked) secondsToNextStep = Math.Min(secondsToNextStep, settings.secondsAfterEveryonePicked);
            secondsToNextStep -= deltaSeconds;
            if (secondsToNextStep <= 0f || SecondsToNewYear <= settings.midnightCountdownSeconds) FinishPicking();
        }

        bool IsTicketFree(int index) => index >= 0 && index < tableTickets.Count && tableTickets[index].ownerPlayerId == "";

        void PickTicket(MatchPlayer player, int index)
        {
            if (player.HasTicket || !IsTicketFree(index)) return;
            player.Ticket = ticketsOnTable[index];
            tableTickets[index].ownerPlayerId = player.PlayerId;
        }

        void FinishPicking()
        {
            foreach (MatchPlayer player in players)
            {
                if (player.HasTicket) continue;
                List<int> freeIndexes = TombalaTicket.CreateRange(0, tableTickets.Count).FindAll(IsTicketFree);
                PickTicket(player, freeIndexes[random.Next(freeIndexes.Count)]);
            }
            for (int number = 1; number <= TombalaTicket.HighestNumber; number++) (IsBlank(number) ? blankBag : numberBag).Add(number);
            PlanEvents();
            StartDrawing(settings.secondsBeforeFirstStone);
        }
    }
}
