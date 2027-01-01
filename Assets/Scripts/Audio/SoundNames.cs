namespace Tombala.Audio
{
    /// <summary>
    /// Oyundaki ses anları. Dosyalar Resources/Audio içinde "ad_numara" diye durur: button_5, button_6...
    /// Aynı adın birden fazla dosyası varsa her çalışta biri rastgele seçilir. Ses değiştirmek için dosyayı değiştirmek yeter.
    /// </summary>
    public static class SoundNames
    {
        // Taşlar ve bohça
        public const string BagRummage = "bag_rummage", StoneOut = "stone_out", StoneReveal = "stone_reveal", StonePlace = "stone_place";
        public const string StoneReturn = "stone_return", StoneMissed = "stone_missed", WrongMark = "wrong_mark";

        // Yanan kenar
        public const string FuseLight = "fuse_light", FuseBurn = "fuse_burn", FuseEnd = "fuse_end";

        // Bilet ve kartlar
        public const string TicketTear = "ticket_tear", TicketDeal = "ticket_deal", TicketPreview = "ticket_preview", TicketPreviewClose = "ticket_preview_close";
        public const string CardWin = "card_win", CardPlay = "card_play", CardEraser = "card_eraser", CardFog = "card_fog";
        public const string CardShield = "card_shield", CardJoker = "card_joker", AttackHit = "attack_hit";

        // Ev olayları
        public const string EventAnnounce = "event_announce", TableShake = "table_shake", PowerCut = "power_cut", PowerBack = "power_back";
        public const string UncleRiddle = "uncle_riddle", Greet = "greet", MidnightTick = "midnight_tick", Midnight = "midnight";
        public const string CatArrive = "cat_arrive", CatPurr = "cat_purr", CatAngry = "cat_angry", CatLeave = "cat_leave";
        public const string TeaArrive = "tea_arrive", TeaStir = "tea_stir", TeaSlide = "tea_slide", TeaSpill = "tea_spill";

        // Bağırmalar
        public const string Cinko = "cinko", Tombala = "tombala", FalseClaim = "false_claim";

        // Menü ve lobi
        public const string Button = "button", Hover = "hover", SettingsOpen = "settings_open";
        public const string PlayerJoin = "player_join", PlayerLeave = "player_leave", MatchStart = "match_start";
    }
}
