using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Команда, которую парсер не разобрал: исходный текст вместе с вложенными строками и продолжениями (<c>else</c>), чтобы
    /// строка пережила пересохранение. Шаблона нет, исполнить нельзя: файл с ней не загружается
    /// (<see cref="ScriptParseResult.IsLoadable"/>).
    /// </summary>
    public sealed class BrokenCommand : Command
    {
        public BrokenCommand(string text, IReadOnlyList<ScriptError> errors)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("Text of a broken command is empty", nameof(text));

            Text = text;
            Errors = errors ?? throw new ArgumentNullException(nameof(errors));
        }

        // Строки файла через \n без общего отступа; заголовок блока - в Title, ID строки - в тексте
        public string Text { get; }

        // Ошибки самой команды и вложенных строк
        public IReadOnlyList<ScriptError> Errors { get; }

        public override UniTask Execute(ScriptContext context)
        {
            throw new InvalidOperationException("The command is not parsed");
        }
    }
}
