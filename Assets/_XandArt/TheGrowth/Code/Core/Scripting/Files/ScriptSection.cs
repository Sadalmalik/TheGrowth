using System;
using System.Collections.Generic;

namespace TheGrowth.Core.Scripting
{
    // Именованная секция файла скрипта: хук карты (OnPlaced), метка диалога
    public sealed class ScriptSection
    {
        public string Name { get; }

        public IReadOnlyList<Command> Commands { get; }

        // Заголовок блока (/// текст прямо над секцией); null - заголовка нет
        public string Title { get; }

        public ScriptSection(string name, IReadOnlyList<Command> commands, string title = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Section name is empty", nameof(name));

            if (name.IndexOf('.') >= 0)
                throw new ArgumentException($"Section name '{name}' contains '.'", nameof(name));

            Name = name;
            Commands = commands ?? Array.Empty<Command>();
            Title = title;
        }
    }
}
