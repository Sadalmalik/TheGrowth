namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Пункт списка <see cref="ProfileChoiceField"/>: значение поля (у <c>bool</c> - 0 и 1) и подпись.
    /// </summary>
    internal readonly struct ProfileChoice
    {
        public int Value { get; }

        public string Text { get; }

        public ProfileChoice(int value, string text)
        {
            Value = value;
            Text = text;
        }
    }
}
