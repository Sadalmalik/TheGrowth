using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;

namespace TheGrowth.EditorTools.SceneObjects
{
    // Вьюхи объектов одной сцены: под корнем локации, конфиг задан и нужного вида, пара "конфиг + место" не повторяется
    public static class SceneObjectViewChecks
    {
        public static List<string> Check(IEnumerable<SceneObjectView> views)
        {
            var errors = new List<string>();
            var shown = new Dictionary<(EntityModel, string), SceneObjectView>();
            foreach (var view in views)
            {
                // Инициализируются только поведения под корнем: такая вьюха не подключится и будет видна всегда
                if (view.GetComponentInParent<LocationRoot>(includeInactive: true) == null)
                    errors.Add($"scene object view '{view.name}' is not under a {nameof(LocationRoot)}");

                if (view.Model == null)
                {
                    errors.Add($"scene object view '{view.name}' has no config");
                    continue;
                }

                errors.AddRange(
                    ModelKindChecks.Check(view).Select(problem => $"scene object view '{view.name}': {problem.Message}"));

                var place = view.Place ?? string.Empty;
                if (shown.TryAdd((view.Model, place), view))
                    continue;

                var other = shown[(view.Model, place)];
                errors.Add(
                    $"scene object views '{other.name}' and '{view.name}' show '{view.Model.Id}' in the same place '{place}'");
            }

            return errors;
        }
    }
}
