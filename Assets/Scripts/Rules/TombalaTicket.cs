using System;
using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>
    /// Bir oyuncunun tombala kartı: 3 satır x 9 sütun. Her satırda 5, toplam 15 sayı vardır.
    /// Sütunlar onluklara göredir: 1-9, 10-19, ... 80-89. Boş kutular 0'dır.
    /// </summary>
    public sealed class TombalaTicket
    {
        public const int RowCount = 3;
        public const int ColumnCount = 9;
        public const int NumbersPerRow = 5;
        public const int NumberCount = RowCount * NumbersPerRow;
        public const int HighestNumber = 89;
        public const int CellCount = RowCount * ColumnCount;

        /// <summary>Kutular satır satır dizilidir: kutu = satır * 9 + sütun.</summary>
        public int[] Cells { get; }

        /// <summary>Kağıdın rengi, 0-7. Bir elde masadaki sekiz kağıdın rengi de farklıdır.</summary>
        public int ColorIndex { get; }

        /// <summary>Daha kağıt seçmemiş oyuncunun boş kağıdı.</summary>
        public static readonly TombalaTicket Empty = new TombalaTicket(new int[CellCount], 0);

        TombalaTicket(int[] cells, int colorIndex)
        {
            Cells = cells;
            ColorIndex = colorIndex;
        }

        public bool Contains(int number) => number > 0 && Array.IndexOf(Cells, number) >= 0;

        public static TombalaTicket CreateRandom(Random random, int colorIndex = 0)
        {
            bool[,] layout;
            do layout = TryCreateLayout(random);
            while (layout == null);

            var cells = new int[CellCount];
            for (int column = 0; column < ColumnCount; column++)
            {
                var filledRows = new List<int>();
                for (int row = 0; row < RowCount; row++)
                    if (layout[row, column]) filledRows.Add(row);

                List<int> numbers = PickColumnNumbers(column, filledRows.Count, random);
                for (int index = 0; index < filledRows.Count; index++)
                    cells[filledRows[index] * ColumnCount + column] = numbers[index];
            }
            return new TombalaTicket(cells, colorIndex);
        }

        /// <summary>Her satıra rastgele 5 dolu kutu seçer. Tamamen boş kalan bir sütun olursa null döner, baştan denenir.</summary>
        static bool[,] TryCreateLayout(Random random)
        {
            var layout = new bool[RowCount, ColumnCount];
            var filledInColumn = new int[ColumnCount];
            for (int row = 0; row < RowCount; row++)
            {
                List<int> columns = CreateRange(0, ColumnCount);
                for (int count = 0; count < NumbersPerRow; count++)
                {
                    int column = TakeRandom(columns, random);
                    layout[row, column] = true;
                    filledInColumn[column]++;
                }
            }
            return Array.IndexOf(filledInColumn, 0) >= 0 ? null : layout;
        }

        /// <summary>Sütunun onluğundan sayı seçer ve küçükten büyüğe dizer (kartta yukarıdan aşağıya artar).</summary>
        static List<int> PickColumnNumbers(int column, int count, Random random)
        {
            int lowest = column == 0 ? 1 : column * 10;
            int highest = column * 10 + 9;
            List<int> candidates = CreateRange(lowest, highest - lowest + 1);
            var picked = new List<int>();
            for (int index = 0; index < count; index++) picked.Add(TakeRandom(candidates, random));
            picked.Sort();
            return picked;
        }

        internal static List<int> CreateRange(int start, int count)
        {
            var range = new List<int>(count);
            for (int offset = 0; offset < count; offset++) range.Add(start + offset);
            return range;
        }

        internal static T TakeRandom<T>(List<T> items, Random random)
        {
            int index = random.Next(items.Count);
            T item = items[index];
            items.RemoveAt(index);
            return item;
        }
    }
}
