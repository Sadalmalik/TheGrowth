using System;

namespace TheGrowth.Core.Scripting
{
    // Секция, которую вызывает игра: хук карты или игровое событие
    public sealed class ScriptSectionDeclaration
    {
        public string Name { get; }

        // Когда вызывается; на русском, для дизайнера
        public string Description { get; }

        public ScriptSectionDeclaration(string name, string description)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description ?? throw new ArgumentNullException(nameof(description));
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
