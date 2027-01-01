namespace Tombala.UI
{
    /// <summary>Taşın üstündeki yazı. Ters dönünce karışan sayıların altı gerçek taşlardaki gibi çizilidir.</summary>
    public static class StoneText
    {
        public static string Of(int number)
        {
            switch (number)
            {
                case 0: return "?"; // dayı çekti, sayıyı bilmece söylüyor
                case 6: case 9: case 16: case 19: case 61: case 66: case 68: case 86: case 89:
                    return "<u>" + number + "</u>";
                default: return number.ToString();
            }
        }
    }
}
