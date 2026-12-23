using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TheGrowth.Core.Scripting.Text;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Печать дерева команд в канонический текст: свойства файла первыми (<c>Имя -> [выражение]</c>, по строке), затем
    /// секции; отступ <see cref="ScriptSyntax.IndentWidth"/> пробелов, пустая строка между свойствами и секциями и между
    /// секциями, без пробелов в конце строк, перевод строки <c>\n</c>. Вложенные узлы - в скобках, константы - литералами.
    /// Заголовок блока (<c>/// текст</c>) - строкой над своим элементом.
    /// Незаданный параметр (<see cref="ScriptNode.IsUnset"/>) - <see cref="ScriptSyntax.UnsetValue"/>; значение, которое не
    /// записать, - <see cref="ScriptSyntax.UnknownValue"/> (такой текст не разбирается: место видно сразу). Неразобранные
    /// строки (<see cref="BrokenCommand"/>, <see cref="ScriptProperty.BrokenText"/>) - исходным текстом, меняется только общий
    /// отступ.
    /// </summary>
    public sealed class ScriptPrinter
    {
        // Десятичная запись без экспоненты и без нулей в конце
        private const string DecimalFormat = "0.############################";

        private readonly ScriptRegistry m_Registry;
        private readonly IScriptContentResolver m_Content;
        private readonly IScriptVariableResolver m_Variables;

        public ScriptPrinter(
            ScriptRegistry registry,
            IScriptContentResolver content = null,
            IScriptVariableResolver variables = null)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            m_Content = content;
            m_Variables = variables;
        }

        public string Print(ScriptFile file)
        {
            if (file == null)
                throw new ArgumentNullException(nameof(file));

            var builder = new StringBuilder();
            foreach (var property in file.Properties)
            {
                AppendTitle(builder, 0, property.Title);
                if (property.BrokenText != null)
                {
                    builder.Append(property.BrokenText).Append('\n');
                    continue;
                }

                var type = m_Registry.TryGetProperty(property.Name, out var declaration) ? declaration.Value : null;
                builder.Append(property.Name).Append(' ').Append(ScriptSyntax.PropertyArrow).Append(' ');
                var value = property.IsUnset ? ScriptSyntax.UnsetValue : PrintNode(type, property.Value);
                builder.Append(value).Append('\n');
            }

            for (var i = 0; i < file.Sections.Count; i++)
            {
                if (i > 0 || file.Properties.Count > 0)
                    builder.Append('\n');

                var section = file.Sections[i];
                AppendTitle(builder, 0, section.Title);
                builder.Append(section.Name).Append(':').Append('\n');
                AppendBlock(builder, section.Commands, 1);
            }

            return builder.ToString();
        }

        // Команды блока; depth - уровень отступа первой строки
        public string PrintCommands(IReadOnlyList<Command> commands, int depth = 0)
        {
            var builder = new StringBuilder();
            AppendBlock(builder, commands, depth);
            return builder.ToString();
        }

        public string PrintCommand(Command command, int depth = 0)
        {
            var builder = new StringBuilder();
            AppendCommand(builder, command, depth);
            return builder.ToString();
        }

        // Значение параметра-узла, как оно пишется в строке: [...], $имя, [узел].имя или литерал
        public string PrintNode(object node)
        {
            return PrintNode(null, node);
        }

#region Commands

        private void AppendBlock(StringBuilder builder, IReadOnlyList<Command> commands, int depth)
        {
            if (commands == null)
                return;

            for (var i = 0; i < commands.Count; i++)
            {
                var next = i + 1 < commands.Count ? commands[i + 1] : null;
                AppendCommand(builder, commands[i], depth, next);
            }
        }

        private void AppendCommand(StringBuilder builder, Command command, int depth, Command next = null)
        {
            if (command == null)
                throw new ArgumentException("Block contains a null command");

            if (command is Comment comment)
            {
                if (!string.IsNullOrWhiteSpace(comment.Title))
                    throw new ArgumentException($"Comment cannot have a block title: '{comment.Title}'");

                AppendLine(builder, depth, PrintComment(comment));
                return;
            }

            AppendTitle(builder, depth, command.Title);
            if (command is BrokenCommand broken)
            {
                AppendBroken(builder, depth, broken.Text);
                return;
            }

            var template = ChooseTemplate(command);
            for (var i = 0; i < template.Lines.Count; i++)
            {
                var line = template.Lines[i];
                var block = GetBlock(line, command);
                if (IsOmitted(line, block) && !IsContinuedBy(command, template, i, next))
                    continue;

                var text = PrintLine(line, command);
                if (i == 0 && !string.IsNullOrEmpty(command.LineId))
                    text += " " + ScriptSyntax.LineIdPrefix + command.LineId;

                AppendLine(builder, depth, text);
                AppendBlock(builder, block, depth + 1);
            }
        }

        private static IReadOnlyList<Command> GetBlock(TemplateLine line, Command command)
        {
            return line.Block == null ? null : (IReadOnlyList<Command>)line.Block.Field.GetValue(command);
        }

        private static bool IsOmitted(TemplateLine line, IReadOnlyList<Command> block)
        {
            return line.IsOptional && block is not { Count: > 0 };
        }

        // Пустой else печатается, если следом неразобранный else: без него тот при разборе стал бы веткой этого if
        private static bool IsContinuedBy(Command command, ScriptTemplate template, int lineIndex, Command next)
        {
            if (next is not BrokenCommand broken || !template.Lines[lineIndex].TryGetFirstLiteral(out Token word))
                return false;

            // Строка ниже (finally) уже отделяет команду от следующей
            for (var i = lineIndex + 1; i < template.Lines.Count; i++)
            {
                var line = template.Lines[i];
                if (!IsOmitted(line, GetBlock(line, command)))
                    return false;
            }

            var tokens = Tokenizer.Tokenize(broken.Text);
            return tokens.Count > 0 && tokens[0].SameAs(word);
        }

        private static void AppendBroken(StringBuilder builder, int depth, string text)
        {
            foreach (var line in text.Split('\n'))
            {
                if (line.Length > 0)
                    builder.Append(' ', depth * ScriptSyntax.IndentWidth).Append(line);

                builder.Append('\n');
            }
        }

        private static void AppendTitle(StringBuilder builder, int depth, string title)
        {
            if (!string.IsNullOrWhiteSpace(title))
                AppendLine(builder, depth, $"{ScriptSyntax.TitlePrefix} {ToSingleLine(title).Trim()}");
        }

        // Текст с '/' в начале дал бы заголовок блока (///): отделяется пробелом
        private static string PrintComment(Comment comment)
        {
            var line = ScriptSyntax.CommentPrefix + comment.Text;
            return ScriptSyntax.IsTitle(line) ? $"{ScriptSyntax.CommentPrefix} {comment.Text}" : line;
        }

        private static string ToSingleLine(string text)
        {
            return text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
        }

        private static void AppendLine(StringBuilder builder, int depth, string text)
        {
            builder.Append(' ', depth * ScriptSyntax.IndentWidth).Append(text.TrimEnd()).Append('\n');
        }

        // Самый подробный шаблон, у которого записаны все параметры ([] - тоже запись); иначе - с наименьшим числом пропущенных
        private ScriptTemplate ChooseTemplate(object node)
        {
            if (!m_Registry.TryGetTemplates(node.GetType(), out var templates) || templates.Count == 0)
                throw new InvalidOperationException(
                    $"{node.GetType().FullName} has no [Script] template in the registry");

            ScriptTemplate best = null;
            var bestMissing = int.MaxValue;
            foreach (var template in templates)
            {
                var missing = 0;
                foreach (var param in template.Params)
                {
                    if (!CanPrint(param, node))
                        missing++;
                }

                if (missing == 0)
                    return template;

                if (missing >= bestMissing)
                    continue;

                best = template;
                bestMissing = missing;
            }

            return best;
        }

        private static bool IsUnset(ScriptParam param, object node)
        {
            return node is ScriptNode scriptNode && scriptNode.IsUnset(param);
        }

        private static bool CanPrint(ScriptParam param, object node)
        {
            if (param.IsBlock || IsUnset(param, node))
                return true;

            var value = param.Field.GetValue(node);
            return value switch
            {
                null => false,
                UnityEngine.Object unityObject => unityObject != null,
                ICollection collection => collection.Count > 0,
                SectionRef section => !section.IsEmpty,
                _ => true,
            };
        }

#endregion


#region Values

        private string PrintLine(TemplateLine line, object node)
        {
            var builder = new StringBuilder();
            foreach (var part in line.Parts)
            {
                if (part.Text != null)
                    builder.Append(part.Text);
                else
                    builder.Append(PrintParam(part.Param, node));
            }

            return builder.ToString().Trim();
        }

        private string PrintParam(ScriptParam param, object node)
        {
            if (IsUnset(param, node))
                return ScriptSyntax.UnsetValue;

            var value = param.Field.GetValue(node);
            if (param.IsRest)
                return ToSingleLine((string)value ?? string.Empty);

            if (!param.IsList)
                return PrintValue(param.Value, value);

            if (value is not IList { Count: > 0 } list)
                return ScriptSyntax.UnknownValue;

            var builder = new StringBuilder();
            for (var i = 0; i < list.Count; i++)
            {
                if (i > 0)
                    builder.Append(", ");

                builder.Append(PrintValue(param.Value, list[i]));
            }

            return builder.ToString();
        }

        private string PrintValue(ScriptValueType type, object value)
        {
            return type.IsNode ? PrintNode(type, value) : PrintLiteral(type, value);
        }

        /// <param name="type">Тип параметра; null - неизвестен (печать отдельного узла).</param>
        private string PrintNode(ScriptValueType type, object node)
        {
            if (node == null)
                return ScriptSyntax.UnknownValue;

            if (node is UnsetOwner)
                return ScriptSyntax.UnsetValue;

            if (node is IConstant constant)
            {
                var literal = type?.Constant ?? m_Registry.FindValueType(constant.ValueType);
                return literal is { IsNode: false } ? PrintLiteral(literal, constant.Value) : ScriptSyntax.UnknownValue;
            }

            if (node is ConditionValue { Condition: { } condition })
                return PrintNode(null, condition);

            if (node is IConversionValue { Source: { } source })
                return PrintNode(null, source);

            if (TryPrintVariable(node, out var variable))
                return variable;

            var template = ChooseTemplate(node);
            return "[" + PrintLine(template.Header, node) + "]";
        }

        // Ссылка на переменную: $имя или [узел].имя
        private bool TryPrintVariable(object value, out string text)
        {
            text = null;
            if (m_Variables == null || !m_Variables.TryGetReference(value, out var name, out var owner))
                return false;

            text = owner == null ? "$" + name : PrintNode(null, owner) + "." + name;
            return true;
        }

        private string PrintLiteral(ScriptValueType type, object value)
        {
            switch (type.Kind)
            {
                case ScriptValueKind.Integer:
                case ScriptValueKind.Long:
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
                case ScriptValueKind.Float:
                    return FormatFloat((float)value);
                case ScriptValueKind.Double:
                    return FormatDouble((double)value);
                case ScriptValueKind.Boolean:
                    return (bool)value ? "true" : "false";
                case ScriptValueKind.String:
                    return Tokenizer.QuoteString((string)value ?? string.Empty);
                case ScriptValueKind.Enum:
                    return type.Enum.TryGetMember(value, out var member)
                        ? member.PrintText
                        : Convert.ToString(value, CultureInfo.InvariantCulture);
                case ScriptValueKind.Section:
                    var section = (SectionRef)value;
                    return section.IsEmpty ? ScriptSyntax.UnknownValue : section.ToString();
                case ScriptValueKind.Content:
                    if (value == null || value is UnityEngine.Object unityObject && unityObject == null)
                        return ScriptSyntax.UnknownValue;

                    return m_Content != null && m_Content.TryGetId(value, out string id) ? id : ScriptSyntax.UnknownValue;
                case ScriptValueKind.Variable:
                    return value != null && TryPrintVariable(value, out var variable)
                        ? variable
                        : ScriptSyntax.UnknownValue;
                default:
                    return ScriptSyntax.UnknownValue;
            }
        }

        /// <summary>
        /// Экспонента (<c>1E-05</c>) токенизатором не читается - такие числа печатаются десятичной записью.
        /// Перевод в decimal из float / double округляет до точности исходного типа.
        /// </summary>
        private static string FormatFloat(float value)
        {
            var text = value.ToString("R", CultureInfo.InvariantCulture);
            if (!HasExponent(text))
                return text;

            try
            {
                return ((decimal)value).ToString(DecimalFormat, CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                return text;
            }
        }

        private static string FormatDouble(double value)
        {
            var text = value.ToString("R", CultureInfo.InvariantCulture);
            if (!HasExponent(text))
                return text;

            try
            {
                return ((decimal)value).ToString(DecimalFormat, CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                return text;
            }
        }

        private static bool HasExponent(string text)
        {
            return text.IndexOf('E') >= 0 || text.IndexOf('e') >= 0;
        }

#endregion
    }
}
