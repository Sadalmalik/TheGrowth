namespace TheGrowth.Model.Slots
{
    /// <summary>
    /// ID слотов - стабильные читаемые строки (сейв, отладка, скрипты): <c>&lt;область&gt;/&lt;слот&gt;</c>. Инвентарь игрока -
    /// одна колода хаба; слоты экспедиции - с префиксом <see cref="ExpeditionPrefix"/>: служебные, клетки поля
    /// (<c>exp/field/&lt;ID слота графа&gt;</c>) и слоты связей для объектов механики (<c>exp/link/&lt;ID связи&gt;</c>).
    /// </summary>
    public static class SlotIds
    {
        // Инвентарь игрока: колода хаба, существует всегда
        public const string Inventory = "hub/inventory";

        public const string ExpeditionPrefix = "exp/";

        // Колода экспедиции
        public const string Deck = ExpeditionPrefix + "deck";

        // Рука (способности)
        public const string Hand = ExpeditionPrefix + "hand";

        // Сброс
        public const string Discard = ExpeditionPrefix + "discard";

        // Рюкзак: найденное в экспедиции
        public const string Backpack = ExpeditionPrefix + "backpack";

        public const string FieldPrefix = ExpeditionPrefix + "field/";

        public const string LinkPrefix = ExpeditionPrefix + "link/";

        // Клетка поля по ID слота графа
        public static string Field(string graphSlotId)
        {
            return FieldPrefix + graphSlotId;
        }

        // Слот связи поля по ID связи графа
        public static string Link(string graphLinkId)
        {
            return LinkPrefix + graphLinkId;
        }
    }
}
