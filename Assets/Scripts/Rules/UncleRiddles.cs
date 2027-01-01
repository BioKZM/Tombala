using System;
using System.Collections.Generic;

namespace Tombala.Rules
{
    /// <summary>Taşı dayı çekince sayıyı düz söylemez: çarpım, toplama, çıkarma ya da plaka sorar.</summary>
    public static class UncleRiddles
    {
        static readonly Dictionary<int, string> SpecialRiddles = new Dictionary<int, string>
        {
            { 1, "En küçük taş" }, { 6, "Ankara'nın plakası" }, { 7, "Antalya'nın plakası" }, { 12, "Bir düzine" },
            { 16, "Bursa'nın plakası" }, { 25, "Bir çeyrek asır" }, { 27, "Antep'in plakası" }, { 33, "Mersin'in plakası" },
            { 34, "İstanbul'un plakası" }, { 35, "İzmir'in plakası" }, { 42, "Konya'nın plakası" }, { 45, "Doksanın yarısı" },
            { 50, "Yarım asır" }, { 55, "Samsun'un plakası" }, { 61, "Trabzon'un plakası" }, { 72, "Batman'ın plakası" }, { 89, "En büyük taş" }
        };

        public static string Create(int number, Random random)
        {
            if (SpecialRiddles.TryGetValue(number, out string special) && random.Next(3) > 0) return special;

            List<string> products = FindProducts(number);
            if (products.Count > 0 && random.Next(4) > 0) return products[random.Next(products.Count)];

            int difference = random.Next(2, 10);
            bool canAdd = number - difference >= 1;
            return canAdd && random.Next(2) == 0
                ? (number - difference) + " artı " + difference
                : (number + difference) + " eksi " + difference;
        }

        static List<string> FindProducts(int number)
        {
            var products = new List<string>();
            for (int first = 2; first <= 9; first++)
                if (number % first == 0 && number / first >= 2 && number / first <= 10) products.Add(first + " kere " + number / first);
            return products;
        }
    }
}
