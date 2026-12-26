using System.Collections.Generic;
using System.Linq;
using TheGrowth.EditorTools.SceneObjects;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Expeditions;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;

namespace TheGrowth.EditorTools.Expeditions
{
    // Экран старта экспедиции в сцене: места локаций, столбцы карт колоды и выбора, кнопка. Теги столбцов сверяет валидатор контента
    public static class ExpeditionStartChecks
    {
        public static List<string> Check(
            IReadOnlyList<LocationPlace> places,
            IReadOnlyList<LocationDeckView> decks,
            IReadOnlyList<LoadoutFilter> filters,
            IReadOnlyList<ExpeditionStartButton> buttons)
        {
            var errors = new List<string>();
            foreach (var place in places)
                errors.AddRange(CheckPlace(place).Select(error => $"location place '{place.name}' {error}"));

            var groups = places.Where(place => place.Location != null).GroupBy(place => place.Location);
            foreach (var group in groups.Where(group => group.Count() > 1))
            {
                var names = string.Join(", ", group.Select(place => $"'{place.name}'"));
                errors.Add($"location '{group.Key.Id}' has several places: {names}");
            }

            foreach (var deck in decks.Where(deck => !IsUnderRoot(deck)))
                errors.Add($"location deck view '{deck.name}' is not under a {nameof(LocationRoot)}");

            errors.AddRange(filters.Where(filter => !HasScreen(filter)).Select(filter =>
                $"loadout column '{filter.name}' needs an area with {nameof(ExpeditionStartScreen)}"));
            foreach (var button in buttons.Where(button => button.Picture == null))
                errors.Add($"expedition start button '{button.name}' has no picture renderer");

            return errors;
        }

        private static IEnumerable<string> CheckPlace(LocationPlace place)
        {
            if (!IsUnderRoot(place))
                yield return $"is not under a {nameof(LocationRoot)}";

            if (place.Location == null)
                yield return "has no location";
            else if (place.Location.Type != LocationType.Expedition)
                yield return $"has the location '{place.Location.Id}', which is not an expedition";

            if (place.Picture == null)
                yield return "has no picture renderer";

            if (!SceneObjectViewChecks.HasCollider(place))
                yield return "has no collider";

            if (SceneObjectViewChecks.CheckPicture(place.Hover) is { } hoverError)
                yield return hoverError;
        }

        // Без экрана пустые позиции выбора не заполняются
        private static bool HasScreen(LoadoutFilter filter)
        {
            return filter.Area != null && filter.Area.GetComponent<ExpeditionStartScreen>() != null;
        }

        // Инициализируются только поведения под корнем
        private static bool IsUnderRoot(Component component)
        {
            return component.GetComponentInParent<LocationRoot>(includeInactive: true) != null;
        }
    }
}
