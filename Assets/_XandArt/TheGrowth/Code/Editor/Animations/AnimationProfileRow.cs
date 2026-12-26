using System.Collections.Generic;

namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Строка инспектора <see cref="Architecture.ProceduralAnim.AnimationProfile"/>: подпись и поля профиля в ней.
    /// </summary>
    public sealed class AnimationProfileRow
    {
        public string Label { get; }

        public IReadOnlyList<string> Fields { get; }

        public AnimationProfileRow(string label, params string[] fields)
        {
            Label = label;
            Fields = fields;
        }
    }
}
