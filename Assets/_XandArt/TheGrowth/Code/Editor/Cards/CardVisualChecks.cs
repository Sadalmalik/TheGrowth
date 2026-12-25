using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.SpineModels;

namespace TheGrowth.EditorTools.Cards
{
    /// <summary>
    /// Проверки вида карты (<see cref="CardVisualSettings"/>) для валидатора контента: вид - только у карты, переменная числа
    /// есть у карты, в своём префабе заданы узлы и модель Spine с начальной анимацией покоя и скрытыми слотами (ошибки); у
    /// карты нет вида, картинки или рамки (карта показывается заглушкой или без слоя), фона окна нет или его размер не как
    /// у рамки (предупреждения).
    /// </summary>
    public static class CardVisualChecks
    {
        public static List<ConfigProblem> Check(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var problems = new List<ConfigProblem>();
            var visual = model.FindSettings<CardVisualSettings>();
            if (visual == null)
            {
                if (model.Kind == EntityKind.Card)
                    problems.Add(CreateWarning("the card has no visual component"));

                return problems;
            }

            var path = EntityModelFields.GetComponentPath(model, visual);
            if (model.Kind != EntityKind.Card)
                problems.Add(CreateError($"a {model.Kind.ToText()} has a card visual component", path));

            var number = visual.NumberVariable;
            if (!string.IsNullOrEmpty(number) && model.Variables.All(variable => variable.Name != number))
                problems.Add(
                    CreateError(
                        $"the number of the card shows '{number}', the card has no such variable",
                        $"{path}.m_NumberVariable"));

            if (visual.Prefab != null)
            {
                var prefabPath = $"{path}.m_Prefab";
                if (!visual.Prefab.HasNodes)
                    problems.Add(CreateError($"the view prefab '{visual.Prefab.name}' has empty animation nodes", prefabPath));

                if (visual.ShowAsWindow && visual.Prefab.WindowMaterial == null)
                    problems.Add(CreateError($"the view prefab '{visual.Prefab.name}' has no window material", prefabPath));

                CheckSpine(visual.Prefab, prefabPath, problems);
                return problems;
            }

            if (visual.Picture == null)
                problems.Add(CreateWarning("the card visual has no picture", $"{path}.m_Picture"));

            if (visual.Frame == null)
                problems.Add(CreateWarning("the card visual has no frame", $"{path}.m_Frame"));

            if (!visual.ShowAsWindow)
                return problems;

            var backgroundPath = $"{path}.m_Background";
            if (visual.Background == null)
            {
                problems.Add(CreateWarning("the window card has no background", backgroundPath));
            }
            else if (visual.Frame != null && visual.Background.bounds.size != visual.Frame.bounds.size)
            {
                problems.Add(
                    CreateWarning(
                        $"the window background '{visual.Background.name}' and the frame have different sizes",
                        backgroundPath));
            }

            return problems;
        }

        private static void CheckSpine(CardView prefab, string path, List<ConfigProblem> problems)
        {
            var spine = prefab.Spine;
            var animators = prefab.GetComponentsInChildren<SpineAnimator>(includeInactive: true);
            if (animators.Any(animator => animator != spine))
                problems.Add(
                    CreateError($"the view prefab '{prefab.name}' has a SpineAnimator that is not set in the view", path));

            if (spine == null)
                return;

            if (!spine.HasModel)
            {
                problems.Add(CreateError($"the view prefab '{prefab.name}' has no Spine model", path));
                return;
            }

            if (!spine.HasAnimation(spine.InitialIdle))
                problems.Add(
                    CreateError(
                        $"the view prefab '{prefab.name}': the Spine model has no initial idle animation '{spine.InitialIdle}'",
                        path));

            foreach (var slotName in spine.HiddenSlots.Where(name => !spine.HasSlot(name)))
                problems.Add(
                    CreateError(
                        $"the view prefab '{prefab.name}': the Spine model has no hidden slot '{slotName}'",
                        path));
        }

        private static ConfigProblem CreateError(string message, string path)
        {
            return new ConfigProblem(ContentErrorKind.InvalidVisual, message, path);
        }

        private static ConfigProblem CreateWarning(string message, string path = null)
        {
            return new ConfigProblem(ContentErrorKind.InvalidVisual, message, path, isWarning: true);
        }
    }
}
