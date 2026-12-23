using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using UnityEditor;

namespace TheGrowth.EditorTools.Flow
{
    /// <summary>
    /// Пресет экспедиции, выбранный для Play из сцены локации (<see cref="PlayModeStart"/>), - отдельно для каждой локации.
    /// Хранится в UserSettings проекта (не в VCS), как и "Run as game".
    /// </summary>
    public static class ExpeditionPresetSelection
    {
        private const string KeyPrefix = "TheGrowth.PlayModeStart.Preset.";

        // Сохраненный ID пресета; пусто - не выбран. Пресета с этим ID в локации уже может не быть
        public static string GetId(string locationId)
        {
            return EditorUserSettings.GetConfigValue(KeyPrefix + locationId);
        }

        // Выбранный пресет; не выбран или удален - первый; у локации нет пресетов - null
        public static ExpeditionPreset Get(LocationModel location)
        {
            return location.FindPreset(GetId(location.Id));
        }

        // null - сбросить выбор
        public static void Set(LocationModel location, ExpeditionPreset preset)
        {
            EditorUserSettings.SetConfigValue(KeyPrefix + location.Id, preset != null ? preset.Id : null);
        }
    }
}
