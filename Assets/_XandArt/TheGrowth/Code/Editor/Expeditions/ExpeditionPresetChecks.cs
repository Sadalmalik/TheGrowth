using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;

namespace TheGrowth.EditorTools.Expeditions
{
    /// <summary>
    /// Проверки пресетов экспедиции. Предупреждения валидатора контента: герой, с которым экспедиция не начнётся, карты, которые
    /// не попадут в руку (<see cref="ExpeditionPreset.CheckHand"/>), пустые элементы списка пресетов локации и пресеты локации
    /// другого типа. Занятый ID - для инспектора (валидатор проверяет ID всего контента сам).
    /// </summary>
    public static class ExpeditionPresetChecks
    {
        // Пустой ID считается свободным: его заполнит сборка реестра
        public static bool IsIdFree(ExpeditionPreset preset, IEnumerable<ContentAsset> assets, out string reason)
        {
            reason = null;
            if (string.IsNullOrEmpty(preset.Id))
                return true;

            var other = assets.OfType<ExpeditionPreset>().FirstOrDefault(item => item != preset && item.Id == preset.Id);
            if (other != null)
                reason = $"the id is taken by the preset '{other.name}'";

            return other == null;
        }

        public static List<string> Check(ExpeditionPreset preset, int handCapacity)
        {
            if (preset == null)
                throw new ArgumentNullException(nameof(preset));

            var warnings = new List<string>();
            if (!HeroRules.CanBeHero(preset.Hero, out string reason))
                warnings.Add($"{reason}: the expedition does not start");

            var reasons = preset.CheckHand(handCapacity);
            for (var i = 0; i < reasons.Length; i++)
            {
                if (reasons[i] != null)
                    warnings.Add($"hand[{i}] is skipped: {reasons[i]}");
            }

            return warnings;
        }

        public static List<string> CheckLocation(LocationModel location)
        {
            if (location == null)
                throw new ArgumentNullException(nameof(location));

            var warnings = new List<string>();
            if (location.Presets.Count > 0 && location.Type != LocationType.Expedition)
                warnings.Add("expedition presets are ignored: the location is not an expedition");

            for (var i = 0; i < location.Presets.Count; i++)
            {
                if (location.Presets[i] == null)
                    warnings.Add($"expedition preset {i} is not set");
            }

            return warnings;
        }
    }
}
