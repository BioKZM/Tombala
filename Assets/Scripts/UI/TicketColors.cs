namespace Tombala.UI
{
    /// <summary>Kağıt renklerinin USS sınıfları. Renk sırası Art klasöründeki rival_N ve ticket_frame_N görselleriyle aynıdır.</summary>
    public static class TicketColors
    {
        public static string MiniClass(int colorIndex) => "art-rival-" + colorIndex;
        public static string LargeClass(int colorIndex) => "ticket-color--" + colorIndex;
    }
}
