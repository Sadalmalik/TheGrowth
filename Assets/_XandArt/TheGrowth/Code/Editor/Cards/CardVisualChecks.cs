using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Cards;

namespace TheGrowth.EditorTools.Cards
{
    /// <summary>
    /// Проверки вида карты (<see cref="CardVisualSettings"/>) для валидатора контента: вид - только у карты, переменная числа
    /// есть у карты, в своём префабе заданы узлы (ошибки); у карты нет вида, картинки или рамки (предупреждения: карта
    /// показывается заглушкой или без слоя).
    /// </summary>
    public static class CardVisualChecks
    {
        public static List<(string Message, bool IsWarning)> Check(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var problems = new List<(string, bool)>();
            var visual = model.Components.OfType<CardVisualSettings>().FirstOrDefault();
            if (visual == null)
            {
                if (model.Kind == EntityKind.Card)
                    problems.Add(("the card has no visual component", true));

                return problems;
            }

            if (model.Kind != EntityKind.Card)
                problems.Add(($"a {model.Kind.ToText()} has a card visual component", false));

            var number = visual.NumberVariable;
            if (!string.IsNullOrEmpty(number) && model.Variables.All(variable => variable.Name != number))
                problems.Add(($"the number of the card shows '{number}', the card has no such variable", false));

            if (visual.Prefab != null)
            {
                if (!visual.Prefab.HasNodes)
                    problems.Add(($"the view prefab '{visual.Prefab.name}' has empty animation nodes", false));

                return problems;
            }

            if (visual.Picture == null)
                problems.Add(("the card visual has no picture", true));

            if (visual.Frame == null)
                problems.Add(("the card visual has no frame", true));

            return problems;
        }
    }
}
