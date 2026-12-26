namespace TheGrowth.Model.Locations
{
    // DTO секции locations (LocationSystem). Имена полей - ключи JSON: переименование поля - миграция
    public sealed class LocationSave
    {
        // ID текущей локации; null - локации нет
        public string Current;

        /// <summary>ID последнего хаба, в который входила сессия; null - не входила (поля нет в сейвах до T077 - миграция не нужна).</summary>
        public string LastHub;

        // Текущая область сцены; пусто - стартовая (нет в сейве - то же самое, миграция не нужна)
        public string Area;
    }
}
