using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Дерево скрипта - в блоки строк по шаблонам. Значение параметра стоит в строке; именем в строке и блоком под ней -
    /// наборы и фигуры с параметрами, <c>or</c> / <c>and</c> / <c>except</c> и узлы, границы которых в строке без скобок не
    /// видны (<see cref="IsUnderRow"/>).
    /// </summary>
    internal sealed class ScriptDocumentBuilder
    {
        private const string AnySlotText = "any slot";

        private readonly ScriptProjectLanguage m_Language;
        private readonly ScriptTreeEditing m_Editing;
        private readonly Dictionary<string, int> m_CountsByTitle = new Dictionary<string, int>();
        private ScriptSectionBlock m_Section;

        public ScriptDocumentBuilder(ScriptProjectLanguage language)
        {
            m_Language = language;
            m_Editing = new ScriptTreeEditing(language);
        }

        public IReadOnlyList<ScriptSectionBlock> Build(ScriptFile file)
        {
            var sections = new List<ScriptSectionBlock>();
            foreach (var property in file.Properties)
            {
                m_Language.Parser.Registry.TryGetProperty(property.Name, out ScriptPropertyDeclaration declaration);
                m_Section = new ScriptSectionBlock(property, declaration?.Value) { Preview = CreatePreview(property) };
                m_Section.Group.Add(CreateProperty(property, m_Section.Group.Place));
                sections.Add(m_Section);
            }

            foreach (var section in file.Sections)
            {
                m_Section = new ScriptSectionBlock(section);
                for (var i = 0; i < section.Commands.Count; i++)
                {
                    var place = ScriptPlace.InSection(section, i);
                    m_Section.Group.Add(CreateCommand(section.Commands[i], place, null, $"{m_Section.Key}/{i}"));
                }

                sections.Add(m_Section);
            }

            return sections;
        }

        private ShapePreview CreatePreview(ScriptProperty property)
        {
            var builder = ShapePreviewBuilder.GetShared(m_Language.Parser.Registry);
            return property.IsUnset ? null : builder.Build(property.Value);
        }

        private ScriptBlock CreateProperty(ScriptProperty property, ScriptPlace place)
        {
            var path = $"{m_Section.Key}/0";
            if (property.BrokenText != null)
            {
                var broken = new ScriptBlock(m_Section, null, place, path) { Errors = property.Errors };
                AddRow(broken).Add(new ScriptSegment(ScriptSegmentKind.Broken, property.BrokenText));
                return broken;
            }

            if (!property.IsUnset || property.UnsetParamError != null)
                return CreateExpression(place, null, path);

            var empty = new ScriptBlock(m_Section, null, place, path);
            AddRow(empty).Add(new ScriptSegment(ScriptSegmentKind.AnySlot, AnySlotText, place));
            return empty;
        }

#region Commands

        private ScriptBlock CreateCommand(Command command, ScriptPlace place, ScriptBlock parent, string path)
        {
            var block = new ScriptBlock(m_Section, parent, place, path) { Command = command };
            if (command.Title != null)
                block.FoldKey = CreateFoldKey(command.Title);

            switch (command)
            {
                case Comment comment:
                    AddRow(block).Add(new ScriptSegment(ScriptSegmentKind.Comment, ScriptSyntax.CommentPrefix + comment.Text));
                    return block;
                case BrokenCommand broken:
                    block.Errors = broken.Errors;
                    AddRow(block).Add(new ScriptSegment(ScriptSegmentKind.Broken, broken.Text));
                    return block;
            }

            var template = GetTemplate(command);
            bool hasBlocks = template.Lines.Any(line => line.Block != null);
            var wordKind = hasBlocks ? ScriptSegmentKind.Keyword : ScriptSegmentKind.Word;
            foreach (var line in template.Lines)
            {
                var commands = line.Block != null ? (IReadOnlyList<Command>)line.Block.Field.GetValue(command) : null;
                if (line.IsOptional && commands is not { Count: > 0 })
                    continue;

                var row = AddRow(block);
                AddParts(row, line, place, template, wordKind);
                if (line.Block != null)
                    row.Add(CreateCommands(line.Block, commands, block));
            }

            return block;
        }

        private ScriptGroup CreateCommands(ScriptParam param, IReadOnlyList<Command> commands, ScriptBlock block)
        {
            var group = new ScriptGroup(ScriptGroupKind.Commands, block.Place.GetChild(param));
            for (var i = 0; i < (commands?.Count ?? 0); i++)
            {
                var place = block.Place.GetChild(param, i);
                group.Add(CreateCommand(commands[i], place, block, block.GetChildPath(param, i)));
            }

            return group;
        }

        private string CreateFoldKey(string title)
        {
            var key = $"{m_Section.Key}/{ScriptSyntax.TitlePrefix}{title}";
            m_CountsByTitle.TryGetValue(key, out int count);
            m_CountsByTitle[key] = count + 1;
            return $"{key}/{count}";
        }

#endregion


#region Expressions

        // Выражение отдельным блоком: свойство, параметр под строкой, операнд
        private ScriptBlock CreateExpression(ScriptPlace place, ScriptBlock parent, string path)
        {
            var block = new ScriptBlock(m_Section, parent, place, path) { CanDelete = m_Editing.CanDelete(place) };
            var node = place.IsUnset ? null : place.GetNode();
            var template = GetTemplate(node);
            var kind = ScriptOperatorTool.GetKind(template);
            if (kind == ScriptOperatorKind.None)
            {
                AddValue(AddRow(block), place, isRoot: true);
                return block;
            }

            var parameters = template.Header.Params;
            var left = place.GetChild(parameters[0]);
            var right = place.GetChild(parameters[1]);
            if (kind == ScriptOperatorKind.Except)
                block.Lead = CreateExpression(left, block, block.GetChildPath(left.Param));

            var row = AddRow(block);
            row.Add(new ScriptSegment(ScriptSegmentKind.Keyword, template.Header.Elements[1].Literal.Text, place));
            if (kind == ScriptOperatorKind.Except)
            {
                row.Add(CreateExpressionGroup(right, block));
                return block;
            }

            var operands = new List<ScriptPlace>();
            CollectOperands(node.GetType(), left, operands);
            CollectOperands(node.GetType(), right, operands);
            var group = new ScriptGroup(ScriptGroupKind.Operands, place);
            for (var i = 0; i < operands.Count; i++)
            {
                var operand = CreateExpression(operands[i], block, $"{path}/{i}");
                operand.IsIndented = operand.Lead != null;
                group.Add(operand);
            }

            row.Add(group);
            return block;
        }

        private ScriptGroup CreateExpressionGroup(ScriptPlace place, ScriptBlock parent)
        {
            var group = new ScriptGroup(ScriptGroupKind.Value, place);
            group.Add(CreateExpression(place, parent, parent.GetChildPath(place.Param, place.Index)));
            return group;
        }

        // Операнды цепочки одинаковых or или and, вложенной с любой стороны
        private void CollectOperands(Type type, ScriptPlace place, List<ScriptPlace> operands)
        {
            var node = place.IsUnset ? null : place.GetNode();
            if (node?.GetType() != type)
            {
                operands.Add(place);
                return;
            }

            foreach (var param in GetTemplate(node).Header.Params)
                CollectOperands(type, place.GetChild(param), operands);
        }

        private ScriptTemplate GetTemplate(object node)
        {
            return m_Language.Parser.Registry.ChooseTemplate(node);
        }

        /// <param name="isRoot">Выражение в своей строке: слова узла без параметров - обычным цветом.</param>
        private void AddValue(ScriptRow row, ScriptPlace place, bool isRoot = false, bool isGlued = false)
        {
            if (place.IsUnset)
            {
                var name = ScriptValueTool.GetName(place);
                row.Add(new ScriptSegment(ScriptSegmentKind.Unset, name, place, isGlued));
                return;
            }

            var value = place.GetNode();
            if (TryAddVariable(row, place, value, isGlued))
                return;

            if (value is IConstant constant)
            {
                AddLiteral(row, place, m_Language.Parser.Registry.FindValueType(constant.ValueType), constant.Value, isGlued);
                return;
            }

            var template = GetTemplate(value);
            if (template == null)
            {
                AddLiteral(row, place, place.Type, value, isGlued);
                return;
            }

            bool isLeaf = template.Header.Params.Count == 0;
            var kind = isLeaf && !isRoot && template.ResultType != null
                ? ScriptValueTool.GetKind(template.ResultType)
                : ScriptSegmentKind.Word;
            AddParts(row, template.Header, place, template, kind, isGlued);
        }

        private bool TryAddVariable(ScriptRow row, ScriptPlace place, object value, bool isGlued)
        {
            var parser = m_Language.Parser;
            if (value == null
                || parser.Variables == null
                || !parser.Variables.TryGetReference(value, out string name, out object owner))
                return false;

            if (owner == null)
            {
                row.Add(new ScriptSegment(ScriptSegmentKind.Variable, $"${name}", place, isGlued));
                return true;
            }

            var ownerType = parser.Registry.GetOwnerValueType(parser.Variables.OwnerType);
            AddValue(row, place.GetVariableOwner(ownerType), isGlued: isGlued);
            row.Add(new ScriptSegment(ScriptSegmentKind.Variable, $".{name}", place, isGlued: true));
            return true;
        }

        private void AddLiteral(
            ScriptRow row,
            ScriptPlace place,
            ScriptValueType type,
            object value,
            bool isGlued)
        {
            var text = type != null && value != null
                ? m_Language.Printer.PrintLiteral(type, value)
                : ScriptSyntax.UnknownValue;
            if (text == ScriptSyntax.UnknownValue)
            {
                row.Add(new ScriptSegment(ScriptSegmentKind.Unknown, text, place, isGlued));
                return;
            }

            // Знак сравнения - часть фразы, а не значение
            bool isSign = type.Kind == ScriptValueKind.Enum && !ScriptSyntax.IsIdentifier(text);
            var kind = isSign ? ScriptSegmentKind.Word : ScriptValueTool.GetKind(type);

            // Единица - слитно с числом: 2.5m
            bool isSuffix = type.Kind == ScriptValueKind.Enum
                && type.Enum.TryGetMember(value, out ScriptEnumMember member)
                && member.IsSuffix;
            row.Add(new ScriptSegment(kind, ScriptValueTool.FormatSign(text), place, isGlued || isSuffix));
        }

#endregion


#region Template

        /// <param name="place">Место узла, строка которого пишется.</param>
        private void AddParts(
            ScriptRow row,
            TemplateLine line,
            ScriptPlace place,
            ScriptTemplate template,
            ScriptSegmentKind wordKind,
            bool isGlued = false)
        {
            // Слова команды клик не меняет
            var wordsPlace = template.NodeKind != ScriptNodeKind.Command ? place : null;
            for (var i = 0; i < line.Parts.Count; i++)
            {
                var text = line.Parts[i].Text;
                if (text == null)
                {
                    var next = i + 1 < line.Parts.Count ? line.Parts[i + 1].Text : null;
                    bool hasSuffix = !string.IsNullOrEmpty(next) && !char.IsWhiteSpace(next[0]);
                    AddParam(row, place, line.Parts[i].Param, template, isGlued, hasSuffix);
                    isGlued = true;
                    continue;
                }

                // Текст после параметра: слитная часть - к значению, слова после нее всегда через пробел
                if (i > 0)
                {
                    text = AddSuffix(row, text);
                    isGlued = text.Length == 0;
                }

                if (string.IsNullOrWhiteSpace(text))
                    continue;

                row.Add(new ScriptSegment(wordKind, text.Trim(), wordsPlace, isGlued));
                isGlued = !char.IsWhiteSpace(text[text.Length - 1]);
            }
        }

        // Знаки сразу после значения (m, %, :) - к его сегменту; возвращает остаток текста
        private static string AddSuffix(ScriptRow row, string text)
        {
            var length = 0;
            while (length < text.Length && !char.IsWhiteSpace(text[length]))
                length++;

            row.Segments[row.Segments.Count - 1].Suffix += text.Substring(0, length);
            return text.Substring(length);
        }

        /// <param name="hasSuffix">Сразу за параметром - слитный знак шаблона (<c>[Percent]%</c>).</param>
        private void AddParam(
            ScriptRow row,
            ScriptPlace owner,
            ScriptParam param,
            ScriptTemplate template,
            bool isGlued,
            bool hasSuffix)
        {
            var place = owner.GetChild(param);
            if (param.IsRest && !place.IsUnset)
            {
                var text = (string)place.GetValue() ?? string.Empty;
                row.Add(new ScriptSegment(ScriptSegmentKind.Word, text, place, isGlued));
                return;
            }

            if (!param.IsList || place.IsUnset)
            {
                AddParamValue(row, place, template, isGlued, hasSuffix);
                return;
            }

            var count = (place.GetValue() as IList)?.Count ?? 0;
            if (count == 0)
                row.Add(new ScriptSegment(ScriptSegmentKind.Unknown, ScriptSyntax.UnknownValue, place, isGlued));

            for (var i = 0; i < count; i++)
            {
                AddParamValue(row, owner.GetChild(param, i), template, isGlued && i == 0, hasSuffix && i == count - 1);
                if (i < count - 1)
                    AddSuffix(row, ",");
            }
        }

        private void AddParamValue(
            ScriptRow row,
            ScriptPlace place,
            ScriptTemplate template,
            bool isGlued,
            bool hasSuffix)
        {
            if (!IsUnderRow(place, template, hasSuffix))
            {
                AddValue(row, place, isGlued: isGlued);
                return;
            }

            var name = ScriptValueTool.GetName(place);
            row.Add(new ScriptSegment(ScriptValueTool.GetKind(place.Type), name, place, isGlued));
            row.Add(CreateExpressionGroup(place, row.Block));
        }

        // Значение параметра узла с шаблоном parent - именем в строке и блоком под ней
        private bool IsUnderRow(ScriptPlace place, ScriptTemplate parent, bool hasSuffix)
        {
            if (place.IsUnset)
                return false;

            var template = GetTemplate(place.GetNode());
            if (template == null || template.Header.Params.Count == 0)
                return false;

            if (ScriptValueTool.IsSet(template.ResultType) || ScriptOperatorTool.GetKind(template) != ScriptOperatorKind.None)
                return true;

            // Без скобок читались бы иначе: [$a + 1]%, $a - [$b - 1], [random number from 1 to 3] - 1; [$a - $b] - 1 - так же
            bool isInfix = ScriptOperatorTool.IsInfix(template);
            if (hasSuffix && isInfix)
                return true;

            if (!ScriptOperatorTool.IsInfix(parent))
                return false;

            if (parent.NodeKind == ScriptNodeKind.Condition)
                return template.NodeKind == ScriptNodeKind.Condition;

            if (!isInfix)
                return ScriptOperatorTool.CanEndWith(template, parent);

            var parameters = parent.Header.Params;
            return place.Param == parameters[parameters.Count - 1];
        }

#endregion

        private static ScriptRow AddRow(ScriptBlock block)
        {
            var row = new ScriptRow(block);
            block.Add(row);
            return row;
        }
    }
}
