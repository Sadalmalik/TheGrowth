using System;

namespace TheGrowth.Core.Scripting
{
    // Константы и правила языка скриптов, общие для парсера, принтера и редактора
    public static class ScriptSyntax
    {
        // Ширина отступа, которую пишет принтер. Парсер принимает любую постоянную ширину
        public const int IndentWidth = 4;

        public const string ScriptExtension = ".script";

        public const string DialogExtension = ".dialog";

        public const string CommentPrefix = "//";

        // Заголовок блока: строка прямо над командой, свойством или секцией. Проверяется до комментария
        public const string TitlePrefix = "///";

        public const char LineIdPrefix = '#';

        public const int MinLineIdLength = 6;

        public const string UnsetValue = "[]";

        // Значение, которое не записать: null без отметки "не задан", конфиг вне реестра. Парсер такую запись не принимает
        public const string UnknownValue = "[?]";

        // Разделитель свойства файла: Имя -> [выражение]
        public const string PropertyArrow = "->";

        public static bool TryGetFileKind(string extension, out ScriptFileKind kind)
        {
            if (string.Equals(extension, ScriptExtension, StringComparison.OrdinalIgnoreCase))
            {
                kind = ScriptFileKind.Script;
                return true;
            }

            if (string.Equals(extension, DialogExtension, StringComparison.OrdinalIgnoreCase))
            {
                kind = ScriptFileKind.Dialog;
                return true;
            }

            kind = default;
            return false;
        }

        public static string GetExtension(ScriptFileKind kind)
        {
            return kind == ScriptFileKind.Dialog ? DialogExtension : ScriptExtension;
        }

        public static bool IsAllowed(CommandContext context, ScriptFileKind kind)
        {
            return context switch
            {
                CommandContext.DialogOnly => kind == ScriptFileKind.Dialog,
                CommandContext.GameplayOnly => kind == ScriptFileKind.Script,
                _ => true,
            };
        }

        public static bool IsTitle(string line)
        {
            return line != null && line.StartsWith(TitlePrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// Строка с нулевым отступом - свойство файла: идентификатор, затем <see cref="PropertyArrow"/>
        /// (<c>AllowedMoves -> [...]</c>). Проверяется до заголовка секции.
        /// </summary>
        public static bool TryGetPropertyName(string line, out string name)
        {
            name = null;
            if (string.IsNullOrEmpty(line) || !IsIdentifierStart(line[0]))
                return false;

            var end = 1;
            while (end < line.Length && IsIdentifierPart(line[end]))
                end++;

            var arrow = end;
            while (arrow < line.Length && line[arrow] == ' ')
                arrow++;

            if (string.CompareOrdinal(line, arrow, PropertyArrow, 0, PropertyArrow.Length) != 0)
                return false;

            name = line.Substring(0, end);
            return true;
        }

        /// <summary>
        /// Строка с нулевым отступом (без пробелов в конце) - заголовок секции: идентификатор и <c>:</c>, после двоеточия ничего
        /// (<c>OnStep:</c>).
        /// </summary>
        public static bool TryGetSectionName(string line, out string name)
        {
            name = null;
            if (string.IsNullOrEmpty(line) || line[line.Length - 1] != ':')
                return false;

            var candidate = line.Substring(0, line.Length - 1);
            if (!IsIdentifier(candidate))
                return false;

            name = candidate;
            return true;
        }

        // Имя секции, переменной, ID конфига: буква или _, затем буквы, цифры, _
        public static bool IsIdentifier(string text)
        {
            if (string.IsNullOrEmpty(text) || !IsIdentifierStart(text[0]))
                return false;

            for (var i = 1; i < text.Length; i++)
            {
                if (!IsIdentifierPart(text[i]))
                    return false;
            }

            return true;
        }

        public static bool IsIdentifierStart(char c)
        {
            return char.IsLetter(c) || c == '_';
        }

        public static bool IsIdentifierPart(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        /// <summary>
        /// ID строки в конце текста: пробел, <c>#</c> и не менее <see cref="MinLineIdLength"/> латинских букв
        /// или цифр. <paramref name="codeLength"/> - длина текста без ID и пробелов перед ним.
        /// </summary>
        public static bool TryGetLineId(string text, out string id, out int codeLength)
        {
            id = null;
            codeLength = text?.Length ?? 0;
            if (text == null)
                return false;

            var end = text.Length;
            while (end > 0 && text[end - 1] == ' ')
                end--;

            var start = end;
            while (start > 0 && IsLineIdChar(text[start - 1]))
                start--;

            if (end - start < MinLineIdLength || start < 2 || text[start - 1] != LineIdPrefix || text[start - 2] != ' ')
                return false;

            id = text.Substring(start, end - start);
            codeLength = start - 1;
            while (codeLength > 0 && text[codeLength - 1] == ' ')
                codeLength--;

            return true;
        }

        public static bool IsLineId(string id)
        {
            if (id == null || id.Length < MinLineIdLength)
                return false;

            foreach (var c in id)
            {
                if (!IsLineIdChar(c))
                    return false;
            }

            return true;
        }

        private static bool IsLineIdChar(char c)
        {
            return c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';
        }
    }
}
