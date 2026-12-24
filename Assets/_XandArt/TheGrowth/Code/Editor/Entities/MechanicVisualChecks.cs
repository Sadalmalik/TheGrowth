using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.Presentation.Mechanics;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Проверки вида объекта механики (<see cref="MechanicVisualSettings"/>) для валидатора контента: вид - только у механики
    /// (ошибка); вида нет или префаб пуст - предупреждение: игрок не увидит объект на связи.
    /// </summary>
    public static class MechanicVisualChecks
    {
        public static List<ConfigProblem> Check(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var problems = new List<ConfigProblem>();
            var visual = model.FindSettings<MechanicVisualSettings>();
            if (model.Kind != EntityKind.Mechanic)
            {
                if (visual != null)
                    problems.Add(
                        new ConfigProblem(
                            ContentErrorKind.InvalidVisual,
                            $"a {model.Kind.ToText()} has a mechanic visual component",
                            EntityModelFields.GetComponentPath(model, visual)));
            }
            else if (visual == null || visual.Prefab == null)
            {
                var path = visual != null ? EntityModelFields.GetComponentPath(model, visual, "m_Prefab") : null;
                problems.Add(
                    new ConfigProblem(
                        ContentErrorKind.InvalidVisual,
                        "the mechanic has no visual prefab",
                        path,
                        isWarning: true));
            }

            return problems;
        }
    }
}
