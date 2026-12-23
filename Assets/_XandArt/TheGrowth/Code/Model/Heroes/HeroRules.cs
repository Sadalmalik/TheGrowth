using TheGrowth.Core.Entities;

namespace TheGrowth.Model.Heroes
{
    /// <summary>
    /// Правила карт героев и способностей по их конфигам: какая карта - герой и какая способность ему подходит. Общие для выбора
    /// (<c>LoadoutSystem</c>), раскладки (<c>DealSystem</c>) и пресетов экспедиции. Нарушение - причина текстом.
    /// </summary>
    public static class HeroRules
    {
        // Карта героя: вид Card с HeroCardSettings
        public static bool CanBeHero(EntityModel model, out string reason)
        {
            if (model == null)
                reason = "no hero is set";
            else if (IsCard(model, out reason) && model.FindSettings<HeroCardSettings>() == null)
                reason = $"'{model.Id}' is not a hero card";

            return reason == null;
        }

        /// <summary>
        /// Карта способности, подходящая карте героя <paramref name="hero"/> (<see cref="AbilityCardSettings.Fits"/>); null -
        /// героя нет, подходят только способности игрока. Место в руке не проверяется.
        /// </summary>
        public static bool CanBeInHand(EntityModel model, EntityModel hero, out string reason)
        {
            if (model == null)
            {
                reason = "no card is set";
                return false;
            }

            if (!IsCard(model, out reason))
                return false;

            var ability = model.FindSettings<AbilityCardSettings>();
            if (ability == null)
            {
                reason = $"'{model.Id}' is not an ability card";
                return false;
            }

            var character = hero != null ? hero.FindSettings<HeroCardSettings>()?.Character : null;
            if (ability.Fits(character))
                return true;

            reason = hero == null
                ? $"'{model.Id}' belongs to {ability.Owner.Id}, no hero is selected (only player abilities fit)"
                : $"'{model.Id}' belongs to {ability.Owner.Id} and does not fit the hero '{hero.Id}'";
            return false;
        }

        private static bool IsCard(EntityModel model, out string reason)
        {
            reason = model.Kind == EntityKind.Card ? null : $"'{model.Id}' is a {model.Kind.ToText()}, not a card";
            return reason == null;
        }
    }
}
