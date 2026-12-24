using System;
using System.Collections.Generic;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Правка скрипта без интерфейса: разбор текста и каноническая печать - текст, который пишется в файл. Запись запрещена
    /// (<see cref="WriteBlocker"/>), если ID конфигов и переменные разбираются заглушками: печать через заглушку стёрла бы их
    /// (<c>[?]</c>).
    /// </summary>
    public sealed class ScriptEditing
    {
        private readonly ScriptProjectLanguage m_Language;

        public ScriptEditing(ScriptProjectLanguage language)
        {
            m_Language = language ?? throw new ArgumentNullException(nameof(language));
        }

        // Почему файл нельзя записать; null - можно
        public string WriteBlocker => m_Language.Blocker;

        // Разбор text и каноническая печать; неразобранные строки в ней - исходным текстом, с ошибками структуры печати нет
        public ScriptCanonicalText Process(string fileId, ScriptFileKind kind, string text)
        {
            var result = m_Language.Parser.Parse(fileId, kind, text ?? string.Empty);
            var canonical = result.IsWritable ? m_Language.Printer.Print(result.File) : null;
            return new ScriptCanonicalText(canonical, result.Errors);
        }
    }

    // Результат правки: каноническая печать (null - есть ошибки структуры файла) и ошибки разбора с номерами строк
    public sealed class ScriptCanonicalText
    {
        public ScriptCanonicalText(string text, IReadOnlyList<ScriptError> errors)
        {
            Text = text;
            Errors = errors ?? throw new ArgumentNullException(nameof(errors));
        }

        public string Text { get; }

        public IReadOnlyList<ScriptError> Errors { get; }

        // Текст можно записать в файл
        public bool IsValid
            => Text != null;
    }
}
