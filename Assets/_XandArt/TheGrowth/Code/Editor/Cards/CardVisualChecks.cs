using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Cards;

namespace TheGrowth.EditorTools.Cards
{
    /// <summary>
    /// Проверки вида карты (<see cref="CardVisualSettings"/>) для валидатора контента: вид - только у карты, переменная числа
    /// есть у карты, в своём префабе заданы узлы (ошибки); у карты нет вида, картинки или рамки (карта
    /// показывается заглушкой или без слоя), фона окна нет или его размер не как у рамки (предупреждения).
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

                if (visual.ShowAsWindow && visual.Prefab.WindowMaterial == null)
                    problems.Add(($"the view prefab '{visual.Prefab.name}' has no window material", false));

                return problems;
            }

            if (visual.Picture == null)
                problems.Add(("the card visual has no picture", true));

            if (visual.Frame == null)
                problems.Add(("the card visual has no frame", true));

            if (!visual.ShowAsWindow)
                return problems;

            if (visual.Background == null)
                problems.Add(("the window card has no background", true));
            else if (visual.Frame != null && visual.Background.bounds.size != visual.Frame.bounds.size)
                problems.Add(($"the window background '{visual.Background.name}' and the frame have different sizes", true));

            return problems;
        }
    }
}
