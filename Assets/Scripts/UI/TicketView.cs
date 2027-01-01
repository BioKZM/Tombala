using System;
using Tombala.Rules;
using UnityEngine.UIElements;

namespace Tombala.UI
{
    /// <summary>Bir tombala kartı: oyuncunun kendisininki ya da büyütülen rakip kartı. Kutular ve taşlar UXML'de hazır durur; burada sadece sayılar yazılır, taşlar konur kaldırılır.</summary>
    public sealed class TicketView
    {
        const long WrongMarkMilliseconds = 450, ShakeMilliseconds = 350;

        /// <summary>Oyuncu bir sayıya bastı.</summary>
        public event Action<int> NumberClicked;

        readonly VisualElement root;
        readonly Button[] cells = new Button[TombalaTicket.CellCount];
        readonly Label[] numbers = new Label[TombalaTicket.CellCount];
        readonly Label[] stoneNumbers = new Label[TombalaTicket.CellCount];
        int[] shownCells = new int[TombalaTicket.CellCount];
        int shownColor = -1;

        public TicketView(VisualElement root)
        {
            this.root = root;
            for (int index = 0; index < cells.Length; index++)
            {
                int cellIndex = index;
                cells[index] = root.Q<Button>("Cell" + index);
                numbers[index] = cells[index].Q<Label>(className: "cell__number");
                stoneNumbers[index] = cells[index].Q<Label>(className: "cell__stone-number");
                cells[index].clicked += () =>
                {
                    if (shownCells[cellIndex] != 0) NumberClicked?.Invoke(shownCells[cellIndex]);
                };
            }
        }

        public void Show(int[] ticketCells, bool[] markedCells, bool isFoggy = false, bool isLocked = false)
        {
            shownCells = ticketCells;
            for (int index = 0; index < cells.Length; index++)
            {
                int number = shownCells[index];
                numbers[index].text = number == 0 ? "" : number.ToString();
                stoneNumbers[index].text = number == 0 ? "" : StoneText.Of(number);
                cells[index].EnableInClassList("cell--empty", number == 0);
                cells[index].EnableInClassList("cell--marked", markedCells[index]);
            }
            root.EnableInClassList("ticket--fog", isFoggy);
            root.EnableInClassList("ticket--locked", isLocked);
        }

        public void SetColor(int colorIndex)
        {
            if (shownColor == colorIndex) return;
            root.RemoveFromClassList(TicketColors.LargeClass(shownColor));
            root.AddToClassList(TicketColors.LargeClass(colorIndex));
            shownColor = colorIndex;
        }

        /// <summary>Dökülen çayın altındaki kutular bulanır.</summary>
        public void Soak(int firstColumn, int firstRow, int columnCount, int rowCount)
        {
            for (int index = 0; index < cells.Length; index++)
            {
                int column = index % TombalaTicket.ColumnCount, row = index / TombalaTicket.ColumnCount;
                bool isUnderTea = column >= firstColumn && column < firstColumn + columnCount && row >= firstRow && row < firstRow + rowCount;
                cells[index].EnableInClassList("cell--soaked", isUnderTea);
            }
        }

        public void Dry() => Soak(0, 0, 0, 0);

        /// <summary>Joker için sayı seçilirken açık sayılar mavi yazılır.</summary>
        public void SetPicking(bool isPicking) => root.EnableInClassList("ticket--picking", isPicking);

        /// <summary>El başlarken kart aşağıdan masaya kayar.</summary>
        public void SetDealt(bool isDealt) => root.EnableInClassList("ticket--away", !isDealt);

        public void Shake()
        {
            root.AddToClassList("ticket--shake");
            root.schedule.Execute(() => root.RemoveFromClassList("ticket--shake")).StartingIn(ShakeMilliseconds);
        }

        public void FlashWrong(int number)
        {
            int index = Array.IndexOf(shownCells, number);
            if (index < 0) return;
            Button cell = cells[index];
            cell.AddToClassList("cell--wrong");
            cell.schedule.Execute(() => cell.RemoveFromClassList("cell--wrong")).StartingIn(WrongMarkMilliseconds);
        }
    }
}
