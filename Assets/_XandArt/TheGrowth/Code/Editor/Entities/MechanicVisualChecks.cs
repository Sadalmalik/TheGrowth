using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Mechanics;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Проверки вида объекта механики (<see cref="MechanicVisualSettings"/>) для валидатора контента: вид - только у механики
    /// (ошибка); вида нет или префаб пуст - предупреждение: игрок не увидит объект на связи.
    /// </summary>
    public static class MechanicVisualChecks
    {
        public static List<(string Message, bool IsWarning)> Check(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var problems = new List<(string, bool)>();
            var visual = model.Components.OfType<MechanicVisualSettings>().FirstOrDefault();
            if (model.Kind != EntityKind.Mechanic)
            {
                if (visual != null)
                    problems.Add(($"a {model.Kind.ToText()} has a mechanic visual component", false));
            }
            else if (visual == null || visual.Prefab == null)
            {
                problems.Add(("the mechanic has no visual prefab", true));
            }

            return problems;
        }
    }
}
