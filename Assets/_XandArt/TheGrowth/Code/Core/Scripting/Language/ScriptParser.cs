using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheGrowth.Core.Scripting.Text;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Разбор текста скрипта в дерево команд. Работает в билде: скрипты разбираются при загрузке,
    /// в редакторе - ещё и при импорте для проверки. Без состояния между вызовами.
    /// </summary>
    public sealed class ScriptParser
    {
        // Вместо ID файла у команд, разобранных отдельно (TryParseCommands): именем файла быть не может
        private const string CommandsId = "<commands>";

        public ScriptRegistry Registry { get; }

        public IScriptContentResolver Content { get; }

        public IScriptVariableResolver Variables { get; }

        /// <param name="content">ID конфигов; null - ID конфигов в тексте дают ошибку.</param>
        /// <param name="variables">Переменные <c>$имя</c>; null - переменные в тексте дают ошибку.</param>
        public ScriptParser(
            ScriptRegistry registry,
            IScriptContentResolver content = null,
            IScriptVariableResolver variables = null)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            Content = content;
            Variables = variables;
        }

        public ScriptParseResult Parse(string fileId, ScriptFileKind kind, string text)
        {
            if (string.IsNullOrWhiteSpace(fileId))
                throw new ArgumentException("Script file id is empty", nameof(fileId));

            return new ParseSession(Registry, Content, Variables, fileId, kind).Run(text);
        }

        /// <summary>
        /// Одно значение параметра типа <paramref name="type"/> в записи языка: литерал, <c>$имя</c>, <c>[узел]</c>. false -
        /// причина в <paramref name="error"/>. Ограничения параметра (<see cref="ScriptParam.Filters"/>) не проверяются.
        /// </summary>
        public bool TryParseValue(
            ScriptValueType type,
            ScriptFileKind kind,
            string text,
            out object value,
            out string error)
        {
            return new ParseSession(Registry, Content, Variables, "value", kind).TryReadValue(type, text, out value, out error);
        }

        /// <summary>
        /// Команды без секции - обратное к <see cref="ScriptPrinter.PrintCommands"/>. Общий отступ любой; у первой строки он
        /// может быть меньше: текст скопирован с ее середины. false - есть ошибка (незаданный параметр - не ошибка), причина
        /// в <paramref name="error"/>; номер строки в ней - как в <paramref name="text"/>.
        /// </summary>
        public bool TryParseCommands(
            ScriptFileKind kind,
            string text,
            out IReadOnlyList<Command> commands,
            out string error)
        {
            commands = null;
            var lines = (text ?? string.Empty)
                .Replace("\r\n", "\n")
                .Replace('\r', '\n')
                .Split('\n')
                .Select(line => line.TrimEnd())
                .ToList();
            var start = lines.FindIndex(line => line.Length > 0);
            if (start < 0)
            {
                error = "the text is empty";
                return false;
            }

            if (TryParseLines(kind, RemoveIndent(lines), out commands, out error))
                return true;

            var head = lines.Take(start + 1);
            var rest = lines.Skip(start + 1).ToList();
            if (lines[start][0] == ' ' || !TryParseLines(kind, head.Concat(RemoveIndent(rest)), out commands, out _))
                return false;

            error = null;
            return true;
        }

        private bool TryParseLines(
            ScriptFileKind kind,
            IEnumerable<string> lines,
            out IReadOnlyList<Command> commands,
            out string error)
        {
            var indent = new string(' ', ScriptSyntax.IndentWidth);
            var body = lines.Select(line => line.Length > 0 ? indent + line : line).ToList();
            bool isSingle = body.Count(line => line.Length > 0) == 1;
            var result = Parse(CommandsId, kind, $"Commands:\n{string.Join("\n", body)}\n");
            error = result.Errors
                .Where(item => item.Kind != ScriptErrorKind.UnsetParam)
                .Select(item => isSingle ? item.Message : $"line {item.Line - 1}: {item.Message}")
                .FirstOrDefault();
            commands = error == null ? result.File.Sections[0].Commands : null;
            return error == null;
        }

        private static IEnumerable<string> RemoveIndent(IReadOnlyList<string> lines)
        {
            var indent = lines
                .Where(line => line.Length > 0)
                .Select(line => line.Length - line.TrimStart(' ').Length)
                .DefaultIfEmpty()
                .Min();
            return lines.Select(line => line.Length > 0 ? line.Substring(indent) : line);
        }

        // Разбор по имени файла: ID - имя без расширения, тип - по расширению
        public ScriptParseResult ParseFile(string path, string text)
        {
            if (!ScriptSyntax.TryGetFileKind(Path.GetExtension(path), out var kind))
                throw new ArgumentException(
                    $"'{path}' is not a script file ({ScriptSyntax.ScriptExtension}, {ScriptSyntax.DialogExtension})",
                    nameof(path));

            return Parse(GetFileId(path), kind, text);
        }

        // ID файла скрипта: пока имя файла без расширения (ID в заголовке диалога - позже)
        public static string GetFileId(string path)
        {
            return Path.GetFileNameWithoutExtension(path);
        }
    }
}
