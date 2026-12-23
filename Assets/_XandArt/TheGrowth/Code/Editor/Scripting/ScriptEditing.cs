using System;
using System.Collections.Generic;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Правка скрипта в инспекторе (<see cref="ScriptFileImporterEditor"/>) без IMGUI: разбор текста и каноническая печать - текст,
    /// который инспектор рисует и пишет в файл. Запись запрещена (<see cref="WriteBlocker"/>), если ID конфигов и переменные
    /// разбираются заглушками: печать через заглушку стёрла бы их (<c>[?]</c>).
    /// </summary>
    public sealed class ScriptEditing
    {
        private readonly ScriptParser m_Parser;
        private readonly ScriptPrinter m_Printer;

        public ScriptEditing(ScriptParser parser, ScriptPrinter printer, string writeBlocker = null)
        {
            m_Parser = parser ?? throw new ArgumentNullException(nameof(parser));
            m_Printer = printer ?? throw new ArgumentNullException(nameof(printer));
            WriteBlocker = writeBlocker;
        }

        // Почему файл нельзя записать; null - можно
        public string WriteBlocker { get; }

        /// <summary>
        /// Правка по реестру контента проекта (<see cref="ContentRegistryBuilder.RegistryPath"/>). Реестр команд с ошибками - null и
        /// <paramref name="error"/>. Реестра контента нет или в нём пропавшие ссылки - разбор заглушками, запись запрещена.
        /// </summary>
        public static ScriptEditing ForProject(out string error)
        {
            var registry = ScriptImportValidator.GetRegistry(out error);
            if (registry == null)
                return null;

            var content = ScriptImportValidator.GetContentResolver(
                ContentRegistryBuilder.RegistryPath,
                out var warning);
            var variables = ScriptImportValidator.GetVariableResolver(
                ContentRegistryBuilder.RegistryPath,
                out var variablesWarning);
            return new ScriptEditing(new ScriptParser(
                registry,
                content,
                variables), new ScriptPrinter(registry, content, variables),
                warning ?? variablesWarning);
        }

        // Разбор text и каноническая печать; неразобранные строки в ней - исходным текстом, с ошибками структуры печати нет
        public ScriptCanonicalText Process(string fileId, ScriptFileKind kind, string text)
        {
            var result = m_Parser.Parse(fileId, kind, text ?? string.Empty);
            var canonical = result.IsWritable ? m_Printer.Print(result.File) : null;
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
