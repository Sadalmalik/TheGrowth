using System.Collections.Generic;

namespace TheGrowth.Model.Locations
{
    // DTO секции open_locations (OpenLocationsSystem). Имена полей - ключи JSON: переименование поля - миграция
    public sealed class OpenLocationsSave
    {
        // ID локаций в порядке открытия
        public List<string> Locations = new List<string>();
    }
}
