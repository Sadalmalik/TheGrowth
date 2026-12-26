using System.Collections.Generic;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Категории узлов (<see cref="ScriptInfoAttribute"/>) - заголовки групп в списках редактора. <see cref="Commands"/> - у
    /// команд, <see cref="Values"/> - у условий и эвалуаторов; порядок в них - порядок групп в списке.
    /// </summary>
    public static class ScriptCategory
    {
        public const string Cards = "Cards";
        public const string Flow = "Flow";
        public const string Expedition = "Expedition";
        public const string Variables = "Variables";
        public const string Game = "Game";

        public const string Context = "Context";
        public const string FromAnother = "From another card or slot";
        public const string NearCard = "Near a card";
        public const string Field = "Field";
        public const string Decks = "Decks and hand";
        public const string CardOrSlot = "Card or slot";
        public const string Compare = "Compare";
        public const string Logic = "Logic";
        public const string Shapes = "Shapes";
        public const string Combine = "Combine";
        public const string Count = "Count";
        public const string Math = "Math";
        public const string Random = "Random";

        public static readonly IReadOnlyList<string> Commands = new[]
        {
            Cards,
            Flow,
            Expedition,
            Variables,
            Game,
        };

        public static readonly IReadOnlyList<string> Values = new[]
        {
            Context,
            FromAnother,
            NearCard,
            Field,
            Decks,
            CardOrSlot,
            Compare,
            Logic,
            Shapes,
            Combine,
            Count,
            Expedition,
            Math,
            Random,
        };
    }
}
