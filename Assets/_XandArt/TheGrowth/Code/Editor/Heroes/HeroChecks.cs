using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Model.Heroes;

namespace TheGrowth.EditorTools.Heroes
{
    /// <summary>
    /// Проверки карт героев и способностей для валидатора контента:
    /// <list type="bullet">
    /// <item>компонент героя (<see cref="HeroCardSettings"/>) - только у карты, ссылка на персонажа обязательна (ошибки);</item>
    /// <item>компонент героя без тега <see cref="HeroCardSettings.Tag"/> и тег без компонента - предупреждения: скрипты видят
    /// героя по тегу, раскладка и способности - по компоненту;</item>
    /// <item>компонент способности (<see cref="AbilityCardSettings"/>) - только у карты (ошибка); владелец необязателен
    /// (пусто - способность игрока);</item>
    /// <item>карта - герой или способность, но не то и другое сразу (ошибка).</item>
    /// </list>
    /// </summary>
    public static class HeroChecks
    {
        public static List<ConfigProblem> Check(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var problems = new List<ConfigProblem>();
            var hero = model.FindSettings<HeroCardSettings>();
            var ability = model.FindSettings<AbilityCardSettings>();
            var isTagged = model.HasTag(HeroCardSettings.Tag);
            if (hero != null)
            {
                if (model.Kind != EntityKind.Card)
                    problems.Add(
                        new ConfigProblem(
                            ContentErrorKind.InvalidHero,
                            $"a {model.Kind.ToText()} has a hero card component: only cards can be heroes",
                            EntityModelFields.GetComponentPath(model, hero)));

                if (hero.Character == null)
                    problems.Add(
                        new ConfigProblem(
                            ContentErrorKind.InvalidHero,
                            "hero card has no character: set the character of the hero card component",
                            EntityModelFields.GetComponentPath(model, hero, "m_Character")));

                if (!isTagged)
                    problems.Add(
                        new ConfigProblem(
                            ContentErrorKind.InvalidHero,
                            $"hero card is not tagged {HeroCardSettings.Tag}: scripts don't see it as a hero ([card] has tag {HeroCardSettings.Tag})",
                            EntityModelFields.Tags,
                            isWarning: true));
            }
            else if (isTagged)
            {
                problems.Add(
                    new ConfigProblem(
                        ContentErrorKind.InvalidHero,
                        $"the card is tagged {HeroCardSettings.Tag} but has no hero card component: it has no character, add the component or remove the tag",
                        EntityModelFields.Tags,
                        isWarning: true));
            }

            if (ability != null && model.Kind != EntityKind.Card)
                problems.Add(
                    new ConfigProblem(
                        ContentErrorKind.InvalidHero,
                        $"a {model.Kind.ToText()} has an ability card component: only cards can be abilities",
                        EntityModelFields.GetComponentPath(model, ability)));

            if (hero != null && ability != null && model.Kind == EntityKind.Card)
                problems.Add(
                    new ConfigProblem(
                        ContentErrorKind.InvalidHero,
                        "the card has both hero and ability components: remove one",
                        EntityModelFields.GetComponentPath(model, ability)));

            return problems;
        }
    }
}
