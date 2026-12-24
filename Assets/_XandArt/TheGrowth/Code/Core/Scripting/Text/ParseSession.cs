using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TheGrowth.Core.Scripting.Text
{
    /// <summary>
    /// Разбор одного файла. Три шага: строки -> свойства, секции и дерево строк по отступам -> команды по шаблонам.
    /// Ошибки собираются по всему файлу; ошибочная строка вместе с вложенными остаётся в дереве исходным текстом. Ошибки
    /// структуры (<see cref="ScriptErrorKind.Structure"/>) - там, где строка выпадает из дерева или стоит не на своём месте.
    /// </summary>
    internal sealed class ParseSession
    {
        private const string EndOfLine = "end of line";
        private const string EndOfBrackets = "']'";

        private readonly ScriptRegistry m_Registry;
        private readonly IScriptContentResolver m_Content;
        private readonly IScriptVariableResolver m_Variables;
        private readonly string m_FileId;
        private readonly ScriptFileKind m_Kind;
        private readonly List<ScriptError> m_Errors = new List<ScriptError>();
        private readonly List<ScriptProperty> m_Properties = new List<ScriptProperty>();

        // Первый незаданный параметр строк, разобранных после сброса: команды или свойства
        private string m_UnsetParamError;

        // Строки файла; номер строки - с 1
        private string[] m_Lines;

        // Ошибка строки (ScriptErrorKind.Line) после сброса: разбираемая команда или свойство остается исходным текстом
        private bool m_HasLineError;

        private readonly struct Level
        {
            public readonly int Indent;
            public readonly List<OutlineNode> Nodes;

            public Level(int indent, List<OutlineNode> nodes)
            {
                Indent = indent;
                Nodes = nodes;
            }
        }

        public ParseSession(
            ScriptRegistry registry,
            IScriptContentResolver content,
            IScriptVariableResolver variables,
            string fileId,
            ScriptFileKind kind)
        {
            m_Registry = registry;
            m_Content = content;
            m_Variables = variables;
            m_FileId = fileId;
            m_Kind = kind;
        }

        public ScriptParseResult Run(string text)
        {
            var sections = new List<ScriptSection>();
            foreach (var outline in ReadSections(text ?? string.Empty))
            {
                var commands = ParseBlock(outline.Nodes);
                if (!outline.IsDuplicate)
                    sections.Add(new ScriptSection(outline.Name, commands, outline.Title?.Text));
            }

            var errors = m_Errors.OrderBy(e => e.Line).ThenBy(e => e.Column).ToArray();
            return new ScriptParseResult(new ScriptFile(m_FileId, sections, m_Properties), m_Kind, errors);
        }

        // Одно значение типа type вместо файла; false - причина в error. Незаданные параметры внутри - не ошибка
        public bool TryReadValue(ScriptValueType type, string text, out object value, out string error)
        {
            var node = CreateValueNode(text);
            value = CheckValue(type, node) ? ReadWholeValue(type, node) : null;
            error = m_Errors.Where(item => item.Kind == ScriptErrorKind.Line).Select(item => item.Message).FirstOrDefault();
            if (error != null)
                value = null;

            return value != null;
        }

        private static OutlineNode CreateValueNode(string text)
        {
            var content = (text ?? string.Empty).Trim();
            return new OutlineNode
            {
                Line = 1,
                Content = content,
                Tokens = Tokenizer.Tokenize(content),
            };
        }

        private bool CheckValue(ScriptValueType type, OutlineNode node)
        {
            var tokens = node.Tokens;
            var count = tokens.Count;
            if (count == 0 || count == 2 && LineMatcher.IsEmptyBrackets(tokens, 0, count))
            {
                Error(node, 0, $"the value is empty: expected {type.Describe()}");
                return false;
            }

            if (ReportLexicalErrors(node, tokens, 0, count))
                return false;

            var matcher = new LineMatcher();
            matcher.Reset(tokens, count, EndOfLine);
            bool isMatch = type.Kind == ScriptValueKind.Owner
                ? tokens[0].IsPunctuation("[") && LineMatcher.FindClose(tokens, 0, count) == count - 1
                : matcher.MatchValue(type, 0);
            if (!isMatch)
                Error(node, 0, $"'{node.Content}' does not fit here: expected {type.Describe()}");

            return isMatch;
        }

        private object ReadWholeValue(ScriptValueType type, OutlineNode node)
        {
            var count = node.Tokens.Count;
            if (type.Kind == ScriptValueKind.Owner)
                return ParseNode(type, node, 0, count);

            return ReadValue(type, node, 0, count, out object value) ? value : null;
        }

#region Lines and sections

        private List<OutlineSection> ReadSections(string text)
        {
            var sections = new List<OutlineSection>();
            var names = new Dictionary<string, int>();
            var properties = new Dictionary<string, int>();
            var levels = new List<Level>();
            OutlineSection current = null;
            OutlineTitle pendingTitle = null;
            bool orphanReported = false;

            m_Lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            m_Lines[0] = m_Lines[0].TrimStart('\uFEFF');
            for (var i = 0; i < m_Lines.Length; i++)
            {
                var raw = m_Lines[i];
                var number = i + 1;
                if (string.IsNullOrWhiteSpace(raw))
                    continue;

                var indent = 0;
                while (indent < raw.Length && raw[indent] == ' ')
                    indent++;

                if (raw[indent] == '\t')
                {
                    StructureError(number, indent + 1, "tab character in indentation: use spaces");
                    pendingTitle = null;
                    continue;
                }

                var content = raw.Substring(indent).TrimEnd();
                var title = CheckTitle(pendingTitle, indent, content);
                pendingTitle = null;
                if (ScriptSyntax.IsTitle(content) && (indent == 0 || current != null))
                {
                    pendingTitle = ReadTitle(number, indent, content);
                    continue;
                }

                if (indent == 0 && ScriptSyntax.TryGetPropertyName(content, out var property))
                {
                    ReadProperty(property, content, number, title, properties);
                    current = null;
                    levels.Clear();
                    orphanReported = false;
                    continue;
                }

                if (indent == 0)
                {
                    var section = ReadSectionHeader(content, number, names);
                    if (section == null)
                        continue;

                    section.Title = title;
                    sections.Add(section);
                    current = section;
                    levels.Clear();
                    orphanReported = false;
                    continue;
                }

                if (current == null)
                {
                    if (!orphanReported)
                        StructureError(number, indent + 1, "command outside of a section: add a section header 'Name:' above");

                    orphanReported = true;
                    continue;
                }

                var node = CreateNode(number, indent, content);
                node.Title = title;
                Place(current, levels, node);
            }

            if (pendingTitle != null)
                ReportTitle(pendingTitle, "at the end of the file");

            return sections;
        }

        // null - заголовок без текста
        private OutlineTitle ReadTitle(int line, int indent, string content)
        {
            var text = content.Substring(ScriptSyntax.TitlePrefix.Length).Trim();
            if (text.Length > 0)
                return new OutlineTitle { Line = line, Indent = indent, Text = text };

            StructureError(line, indent + 1, $"empty block title: expected text after '{ScriptSyntax.TitlePrefix}'");
            return null;
        }

        // null - заголовка нет или он не подходит к следующей строке (ошибка уже записана)
        private OutlineTitle CheckTitle(OutlineTitle title, int nextIndent, string nextContent)
        {
            if (title == null)
                return null;

            string problem = null;
            if (ScriptSyntax.IsTitle(nextContent))
                problem = "above another block title";
            else if (nextContent.StartsWith(ScriptSyntax.CommentPrefix, StringComparison.Ordinal))
                problem = "above a comment";
            else if (nextIndent < title.Indent)
                problem = "at the end of a block";
            else if (nextIndent > title.Indent)
                problem = "with a smaller indentation than the next line";

            if (problem == null)
                return title;

            ReportTitle(title, problem);
            return null;
        }

        private void ReportTitle(OutlineTitle title, string problem)
        {
            StructureError(
                title.Line,
                title.Indent + 1,
                $"block title {problem}: it must be directly above a command, property or section at the same indentation");
        }

        private OutlineSection ReadSectionHeader(string content, int line, Dictionary<string, int> names)
        {
            if (!ScriptSyntax.TryGetSectionName(content, out var name))
            {
                ReportInvalidHeader(content, line);
                return null;
            }

            var section = new OutlineSection { Name = name, Line = line };
            if (names.TryGetValue(name, out var first))
            {
                StructureError(line, 1, $"section '{name}' is already defined at line {first}");
                section.IsDuplicate = true;
            }
            else
            {
                names.Add(name, line);
            }

            return section;
        }

        /// <summary>Строка с нулевым отступом - не свойство и не заголовок секции (<see cref="ScriptSyntax.TryGetSectionName"/>): ошибка с причиной.</summary>
        private void ReportInvalidHeader(string content, int line)
        {
            if (content.StartsWith(ScriptSyntax.CommentPrefix, StringComparison.Ordinal))
            {
                StructureError(line, 1, "comment at zero indentation: comments must be indented inside a section");
                return;
            }

            var colon = content.IndexOf(':');
            if (colon < 0)
            {
                StructureError(
                    line,
                    1,
                    "text at zero indentation: commands must be indented inside a section, a section header is 'Name:'");
                return;
            }

            var name = content.Substring(0, colon);
            if (colon != content.Length - 1)
            {
                StructureError(line, colon + 2, ScriptSyntax.IsIdentifier(name)
                    ? "section header must have nothing after ':'"
                    : "text at zero indentation: commands must be indented inside a section, a section header is 'Name:'");
                return;
            }

            StructureError(line, 1, $"invalid section name '{name}': use letters, digits and '_', starting with a letter");
        }

        // Строка с ошибкой, в том числе с неизвестным именем, остается исходным текстом; повтор - ошибка структуры
        private void ReadProperty(
            string name,
            string content,
            int line,
            OutlineTitle title,
            Dictionary<string, int> lines)
        {
            bool isDuplicate = lines.TryGetValue(name, out int first);
            if (isDuplicate)
                StructureError(line, 1, $"property '{name}' is already defined at line {first}");
            else
                lines.Add(name, line);

            var firstErrorIndex = m_Errors.Count;
            m_HasLineError = false;
            var property = ParseProperty(name, content, line, title);
            if (m_HasLineError)
            {
                var location = new ScriptLocation(m_FileId, line);
                property = new ScriptProperty(name, m_Lines[line - 1], GetLineErrors(firstErrorIndex), location, title?.Text);
            }

            if (property != null && !isDuplicate)
                m_Properties.Add(property);
        }

        // null - есть ошибка или значение дала заглушка резолвера
        private ScriptProperty ParseProperty(string name, string content, int line, OutlineTitle title)
        {
            if (m_Kind != ScriptFileKind.Script)
            {
                Error(
                    line,
                    1,
                    $"property '{name}': properties are allowed only in script files ({ScriptSyntax.ScriptExtension})");
                return null;
            }

            if (!m_Registry.TryGetProperty(name, out var declaration))
            {
                var known = m_Registry.Properties.Count > 0
                    ? ": expected " + string.Join(", ", m_Registry.Properties.Select(p => p.Name))
                    : string.Empty;
                Error(line, 1, $"unknown property '{name}'{known}");
                return null;
            }

            var tokens = Tokenizer.Tokenize(content);
            var node = new OutlineNode { Line = line, Indent = 0, Content = content, Tokens = tokens };
            if (tokens.Count == 2)
            {
                Error(node, tokens[1].End, $"property '{name}' has no value: expected {declaration.Value.Describe()}");
                return null;
            }

            if (ReportLexicalErrors(node, tokens, 2, tokens.Count))
                return null;

            m_UnsetParamError = null;
            if (tokens.Count == 4 && LineMatcher.IsEmptyBrackets(tokens, 2, tokens.Count))
            {
                if (declaration.Unset == null)
                    ReportUnset(node, tokens[2].Start, $"property '{name}' is not set");

                return CreateProperty(name, declaration.Unset, line, title, isUnset: true);
            }

            var matcher = new LineMatcher();
            matcher.Reset(tokens, tokens.Count, EndOfLine);
            if (!matcher.MatchValue(declaration.Value, 2))
            {
                ReportMismatch(node, tokens, matcher.Furthest, tokens.Count, matcher.Expected, $"property '{name}'");
                return null;
            }

            // Заглушка резолвера переменных (импорт без реестра) дает null: синтаксис проверен, свойства нет
            return ReadValue(declaration.Value, node, 2, tokens.Count, out object value) && value is IEvaluator evaluator
                ? CreateProperty(name, evaluator, line, title, isUnset: false)
                : null;
        }

        private ScriptProperty CreateProperty(
            string name,
            IEvaluator value,
            int line,
            OutlineTitle title,
            bool isUnset)
        {
            var location = new ScriptLocation(m_FileId, line);
            return new ScriptProperty(name, value, location, title?.Text, isUnset, m_UnsetParamError);
        }

        private static OutlineNode CreateNode(int line, int indent, string content)
        {
            var node = new OutlineNode { Line = line, Indent = indent, Content = content };
            if (content.StartsWith(ScriptSyntax.CommentPrefix, StringComparison.Ordinal))
            {
                node.IsComment = true;
                node.Content = content.Substring(ScriptSyntax.CommentPrefix.Length);
                return node;
            }

            if (ScriptSyntax.TryGetLineId(content, out var id, out var codeLength))
            {
                node.LineId = id;
                node.LineIdColumn = indent + content.LastIndexOf(ScriptSyntax.LineIdPrefix) + 1;
                node.Content = content.Substring(0, codeLength);
            }

            node.Tokens = Tokenizer.Tokenize(node.Content);
            return node;
        }

        // Строка - в блок по отступу: глубже - вложена в предыдущую, мельче - закрывает блоки
        private void Place(OutlineSection section, List<Level> levels, OutlineNode node)
        {
            if (levels.Count == 0)
            {
                levels.Add(new Level(node.Indent, section.Nodes));
                section.Nodes.Add(node);
                return;
            }

            var top = levels[levels.Count - 1];
            if (node.Indent > top.Indent)
            {
                var parent = top.Nodes[top.Nodes.Count - 1];
                levels.Add(new Level(node.Indent, parent.Children));
                parent.Children.Add(node);
                return;
            }

            Level? popped = null;
            while (levels.Count > 1 && levels[levels.Count - 1].Indent > node.Indent)
            {
                popped = levels[levels.Count - 1];
                levels.RemoveAt(levels.Count - 1);
            }

            top = levels[levels.Count - 1];
            if (top.Indent == node.Indent)
            {
                top.Nodes.Add(node);
            }
            else if (popped == null)
            {
                StructureError(
                    node.Line,
                    node.Indent + 1,
                    $"indentation is less than of the first line of the section ({top.Indent} spaces)");
                top.Nodes.Add(node);
            }
            else
            {
                StructureError(node.Line, node.Indent + 1, "indentation does not match any outer block");
                levels.Add(popped.Value);
                popped.Value.Nodes.Add(node);
            }
        }

#endregion


#region Commands

        private List<Command> ParseBlock(List<OutlineNode> nodes)
        {
            var commands = new List<Command>();
            var index = 0;
            while (index < nodes.Count)
                commands.Add(ParseStatement(nodes, ref index));

            return commands;
        }

        // Команда или комментарий; с ошибкой в своих строках (не во вложенных командах) - исходным текстом
        private Command ParseStatement(List<OutlineNode> nodes, ref int index)
        {
            var node = nodes[index];
            var firstErrorIndex = m_Errors.Count;
            bool isOuterBroken = m_HasLineError;
            m_HasLineError = false;
            var command = node.IsComment ? ParseComment(nodes, ref index) : ParseCommand(nodes, ref index);
            bool isBroken = m_HasLineError;
            m_HasLineError = isOuterBroken;
            if (!isBroken)
                return command;

            var text = GetSourceText(node, nodes[index - 1]);
            return new BrokenCommand(text, GetLineErrors(firstErrorIndex))
            {
                Location = new ScriptLocation(m_FileId, node.Line),
                Title = node.Title?.Text,
            };
        }

        // Строки файла от first до конца блока last без общего отступа
        private string GetSourceText(OutlineNode first, OutlineNode last)
        {
            while (last.Children.Count > 0)
                last = last.Children[last.Children.Count - 1];

            var lines = m_Lines
                .Skip(first.Line - 1)
                .Take(last.Line - first.Line + 1)
                .Select(line => string.IsNullOrWhiteSpace(line) ? string.Empty : RemoveIndent(line, first.Indent));
            return string.Join("\n", lines);
        }

        // Между строками команды бывает строка с ошибкой структуры и меньшим отступом: снимается сколько есть
        private static string RemoveIndent(string line, int indent)
        {
            var count = 0;
            while (count < indent && count < line.Length && line[count] == ' ')
                count++;

            return line.Substring(count);
        }

        private Command ParseComment(List<OutlineNode> nodes, ref int index)
        {
            var node = nodes[index++];
            ReportUnexpectedChildren(node);
            return new Comment { Text = node.Content, Location = new ScriptLocation(m_FileId, node.Line) };
        }

        // null - только вместе с ошибкой строки
        private Command ParseCommand(List<OutlineNode> nodes, ref int index)
        {
            var node = nodes[index++];
            if (node.Tokens.Count == 0)
            {
                Error(node, 0, "empty command");
                ReportUnexpectedChildren(node);
                return null;
            }

            var match = MatchCommand(node);
            if (match == null)
            {
                TakeFailedCommandLines(nodes, ref index, node);
                return null;
            }

            var template = match.Template;
            if (!(CreateInstance(template, node, 0) is Command command))
            {
                TakeFailedCommandLines(nodes, ref index, node);
                return null;
            }

            command.Location = new ScriptLocation(m_FileId, node.Line);
            command.LineId = node.LineId;
            command.Title = node.Title?.Text;
            CheckContext(template, node, 0);
            AssignCommand(command, match, node);

            var current = node;
            for (var lineIndex = 0; lineIndex < template.Lines.Count; lineIndex++)
            {
                var line = template.Lines[lineIndex];
                if (lineIndex > 0)
                {
                    var next = index < nodes.Count ? nodes[index] : null;
                    if (IsContinuation(line, next))
                    {
                        index++;
                        current = next;
                        ParseContinuation(command, template, line, next);
                    }
                    else if (line.IsOptional)
                    {
                        SetBlock(command, line.Block, new List<Command>());
                        continue;
                    }
                    else
                    {
                        ReportMissingLine(template, line, current, next);
                        break;
                    }
                }

                if (line.Block != null)
                    SetBlock(command, line.Block, ParseBlock(current.Children));
                else
                    ReportUnexpectedChildren(current);
            }

            return command;
        }

        private LineMatch MatchCommand(OutlineNode node)
        {
            var tokens = node.Tokens;
            var first = tokens[0];
            var byLiteral = new List<ScriptTemplate>();
            var byParam = new List<ScriptTemplate>();
            m_Registry.GetCommandCandidates(first, byLiteral, byParam);

            var matcher = new LineMatcher();
            matcher.Reset(tokens, tokens.Count, EndOfLine);
            foreach (var template in byLiteral)
                matcher.Match(template, template.Header, 0);

            var furthest = matcher.Furthest;
            var expected = matcher.Expected.ToArray();
            if (byLiteral.Count > 0)
                matcher.ResetDiagnostics();

            foreach (var template in byParam)
                matcher.Match(template, template.Header, 0);

            if (byLiteral.Count == 0)
            {
                furthest = matcher.Furthest;
                expected = matcher.Expected.ToArray();
            }

            if (matcher.Matches.Count == 1)
                return matcher.Matches[0];

            if (matcher.Matches.Count > 1)
            {
                Error(node, first.Start, DescribeAmbiguity(matcher.Matches));
                return null;
            }

            if (ReportLexicalErrors(node, tokens, 0, tokens.Count))
                return null;

            if (m_Registry.TryGetContinuationOwner(first, out var owner))
            {
                Error(node, first.Start, $"'{first.Text}' continues '{owner.Name}' and cannot start a command: "
                    + $"it must directly follow the block of '{owner.Name}' at the same indentation");
                return null;
            }

            if (byLiteral.Count == 0 && furthest <= 1)
            {
                Error(node, first.Start, $"unknown command '{GetSource(node.Content, first)}'");
                return null;
            }

            var names = byLiteral.Count > 0 ? byLiteral : byParam;
            ReportMismatch(
                node,
                tokens,
                furthest,
                tokens.Count,
                expected,
                $"'{string.Join("' / '", names.Select(t => t.Name).Distinct())}'");
            return null;
        }

        // Вложенные строки проверяются ради их ошибок; продолжения (else после неразобранного if) остаются с командой
        private void TakeFailedCommandLines(List<OutlineNode> nodes, ref int index, OutlineNode node)
        {
            ParseBlock(node.Children);

            var byLiteral = new List<ScriptTemplate>();
            m_Registry.GetCommandCandidates(node.Tokens[0], byLiteral, new List<ScriptTemplate>());
            while (index < nodes.Count)
            {
                var next = nodes[index];
                if (!byLiteral.Any(t => t.Lines.Skip(1).Any(line => IsContinuation(line, next))))
                    return;

                ReportContinuationTitle(next);
                ParseBlock(next.Children);
                index++;
            }
        }

        private static bool IsContinuation(TemplateLine line, OutlineNode next)
        {
            return next is { IsComment: false, Tokens: { Count: > 0 } }
                && line.TryGetFirstLiteral(out var word)
                && next.Tokens[0].SameAs(word);
        }

        // Продолжение (else) - часть команды, своего заголовка у него нет
        private void ReportContinuationTitle(OutlineNode node)
        {
            if (node.Title != null)
                ReportTitle(node.Title, $"above '{node.Tokens[0].Text}'");
        }

        private void ParseContinuation(Command command, ScriptTemplate template, TemplateLine line, OutlineNode node)
        {
            ReportContinuationTitle(node);
            if (node.LineId != null)
                Error(node.Line, node.LineIdColumn, "line id is allowed only on the first line of a command");

            var matcher = new LineMatcher();
            matcher.Reset(node.Tokens, node.Tokens.Count, EndOfLine);
            matcher.Match(template, line, 0);

            if (matcher.Matches.Count == 1)
            {
                AssignCommand(command, matcher.Matches[0], node);
                return;
            }

            if (matcher.Matches.Count > 1)
            {
                Error(node, 0, DescribeAmbiguity(matcher.Matches));
                return;
            }

            if (!ReportLexicalErrors(node, node.Tokens, 0, node.Tokens.Count))
                ReportMismatch(
                    node,
                    node.Tokens,
                    matcher.Furthest,
                    node.Tokens.Count,
                    matcher.Expected,
                    $"'{template.Name}'");
        }

        private void ReportMissingLine(
            ScriptTemplate template,
            TemplateLine line,
            OutlineNode current,
            OutlineNode next)
        {
            if (next != null)
                Error(next, 0, $"expected '{line}' (continuation of '{template.Name}' at line {current.Line})");
            else
                Error(current, 0, $"'{template.Name}': missing line '{line}' after the block");
        }

        private static void SetBlock(Command command, ScriptParam block, List<Command> commands)
        {
            block.Field.SetValue(command, commands);
        }

        private void ReportUnexpectedChildren(OutlineNode node)
        {
            if (node.Children.Count == 0)
                return;

            var child = node.Children[0];
            Error(child.Line, child.Indent + 1, "unexpected indentation: the line above has no block");
            ParseBlock(node.Children);
        }

#endregion


#region Values

        private void AssignCommand(Command command, LineMatch match, OutlineNode node)
        {
            m_UnsetParamError = null;
            Assign(command, match, node);
            command.UnsetParamError ??= m_UnsetParamError;
        }

        // Параметры строки; параметры с типом от другого параметра (ScriptParam.TypeSource) - после остальных
        private void Assign(ScriptNode target, LineMatch match, OutlineNode node)
        {
            var parameters = match.Line.Params;
            for (var slot = 0; slot < parameters.Count; slot++)
            {
                var param = parameters[slot];
                var span = match.Spans[slot];
                if (IsUnset(param, span, node))
                {
                    target.MarkUnset(param);
                    ReportUnset(
                        node,
                        node.Tokens[span.Start].Start,
                        $"'{match.Template.Name}': parameter [{param.Name}] is not set");
                    continue;
                }

                if (param.TypeSource == null)
                    AssignParam(target, param, span, node, param.Value);
            }

            for (var slot = 0; slot < parameters.Count; slot++)
            {
                var param = parameters[slot];
                if (param.TypeSource == null || target.IsUnset(param))
                    continue;

                var span = match.Spans[slot];
                var type = param.GetValueType(target);
                if (type != null)
                {
                    AssignParam(target, param, span, node, type);
                    continue;
                }

                var sourceType = param.GetSourceType(target);
                Error(
                    node,
                    node.Tokens[span.Start].Start,
                    $"values of type {sourceType.Name} are not supported here (from [{param.TypeSource.Name}])");
            }
        }

        private static bool IsUnset(ScriptParam param, ParamSpan span, OutlineNode node)
        {
            return !param.IsRest
                && span.End == span.Start + 2
                && LineMatcher.IsEmptyBrackets(node.Tokens, span.Start, span.End);
        }

        private void AssignParam(
            ScriptNode target,
            ScriptParam param,
            ParamSpan span,
            OutlineNode node,
            ScriptValueType type)
        {
            if (param.IsRest)
            {
                var text = span.Start < span.End
                    ? node.Content.Substring(node.Tokens[span.Start].Start).Trim()
                    : string.Empty;
                target.SetValue(param, text);
                return;
            }

            if (!param.IsList)
            {
                if (ReadValue(type, node, span.Start, span.End, out var value)
                    && CheckFilters(param, value, node, span.Start))
                    target.SetValue(param, value);

                return;
            }

            var list = (IList)Activator.CreateInstance(param.FieldType);
            bool valid = true;
            foreach (var item in SplitList(node.Tokens, span))
            {
                if (item.End == item.Start + 2 && LineMatcher.IsEmptyBrackets(node.Tokens, item.Start, item.End))
                {
                    Error(node, node.Tokens[item.Start].Start, $"[{param.Name}]: an item of a list cannot be empty");
                    valid = false;
                }
                else if (ReadValue(type, node, item.Start, item.End, out object value)
                    && CheckFilters(param, value, node, item.Start))
                    list.Add(value);
                else
                    valid = false;
            }

            if (valid)
                target.SetValue(param, list);
        }

        // Ограничения параметра (ScriptParam.Filters) для разобранного значения; нарушение - ошибка разбора
        private bool CheckFilters(ScriptParam param, object value, OutlineNode node, int start)
        {
            bool valid = true;
            foreach (var filter in param.Filters)
            {
                var error = filter.Check(value);
                if (error == null)
                    continue;

                Error(node, node.Tokens[start].Start, $"[{param.Name}]: {error}");
                valid = false;
            }

            return valid;
        }

        private static List<ParamSpan> SplitList(List<Token> tokens, ParamSpan span)
        {
            var items = new List<ParamSpan>();
            var depth = 0;
            var start = span.Start;
            for (var i = span.Start; i < span.End; i++)
            {
                var token = tokens[i];
                if (token.IsPunctuation("["))
                {
                    depth++;
                }
                else if (token.IsPunctuation("]"))
                {
                    depth--;
                }
                else if (depth == 0 && token.IsPunctuation(","))
                {
                    items.Add(new ParamSpan(start, i));
                    start = i + 1;
                }
            }

            items.Add(new ParamSpan(start, span.End));
            return items;
        }

        private bool ReadValue(
            ScriptValueType type,
            OutlineNode node,
            int start,
            int end,
            out object value)
        {
            value = null;
            var token = node.Tokens[start];
            if (type.Kind == ScriptValueKind.Variable)
                return ReadVariable(type, node, start, end, out value);

            if (!type.IsNode)
                return ReadLiteral(type, node, start, end, out value);

            if (token.IsPunctuation("["))
            {
                if (IsOwnedVariable(node.Tokens, start, end))
                    return ResolveOwnedVariable(type, node, start, end, out value);

                value = ParseNode(type, node, start, end);
                return value != null;
            }

            if (token.Kind == TokenKind.Variable)
                return ResolveVariable(type, node, token, null, out value);

            if (type.Kind == ScriptValueKind.Value)
                return ReadUntypedLiteral(type, node, start, end, out value);

            if (type.Constant == null || !ReadLiteral(type.Constant, node, start, end, out var literal))
                return false;

            value = Activator.CreateInstance(type.ConstantType, literal);
            return true;
        }

        // Литерал значения без заданного типа: тип - по виду литерала (число, строка, true / false)
        private bool ReadUntypedLiteral(
            ScriptValueType type,
            OutlineNode node,
            int start,
            int end,
            out object value)
        {
            value = null;
            var token = node.Tokens[start];
            Type resultType = null;
            if (token.Kind == TokenKind.Number || token.IsPunctuation("-"))
                resultType = typeof(int);
            else if (token.Kind == TokenKind.String)
                resultType = typeof(string);
            else if (token.Is(TokenKind.Identifier, "true") || token.Is(TokenKind.Identifier, "false"))
                resultType = typeof(bool);

            if (resultType != null && type.Typed.TryGetValue(resultType, out var typed))
                return ReadValue(typed, node, start, end, out value);

            Error(
                node,
                token.Start,
                $"'{node.Content.Substring(token.Start, node.Tokens[end - 1].End - token.Start)}' is not a valid value: expected {type.Describe()}");
            return false;
        }

        // Переменная для записи: $имя или [узел].имя
        private bool ReadVariable(
            ScriptValueType type,
            OutlineNode node,
            int start,
            int end,
            out object value)
        {
            var token = node.Tokens[start];
            if (token.Kind == TokenKind.Variable)
                return ResolveVariable(type, node, token, null, out value);

            if (token.IsPunctuation("[") && IsOwnedVariable(node.Tokens, start, end))
                return ResolveOwnedVariable(type, node, start, end, out value);

            value = null;
            Error(node, token.Start, $"expected {type.Describe()}");
            return false;
        }

        // [start, end) - [...].имя: скобка закрывается за два токена до конца
        private static bool IsOwnedVariable(List<Token> tokens, int start, int end)
        {
            var close = LineMatcher.FindClose(tokens, start, end);
            return close == end - 3 && LineMatcher.TryGetOwnedEnd(tokens, close, end, out _);
        }

        // [узел].имя: узел владельца разбирается как эвалуатор типа владельца из резолвера
        private bool ResolveOwnedVariable(
            ScriptValueType type,
            OutlineNode node,
            int start,
            int end,
            out object value)
        {
            value = null;
            var name = node.Tokens[end - 1];
            if (m_Variables == null)
            {
                Error(node, name.Start, $"variable '[...].{name.Text}' cannot be resolved: no variable resolver");
                return false;
            }

            if (m_Variables.OwnerType == null)
            {
                Error(
                    node,
                    node.Tokens[start].Start,
                    $"variable '[...].{name.Text}': variables of owners are not supported");
                return false;
            }

            object owner;
            if (LineMatcher.IsEmptyBrackets(node.Tokens, start, end))
            {
                ReportUnset(node, node.Tokens[start].Start, $"variable '[].{name.Text}': the owner is not set");
                owner = new UnsetOwner(m_Variables.OwnerType);
            }
            else
            {
                owner = ParseNode(m_Registry.GetOwnerValueType(m_Variables.OwnerType), node, start, end - 2);
            }

            return owner != null && ResolveVariable(type, node, name, owner, out value);
        }

        private bool ReadLiteral(
            ScriptValueType type,
            OutlineNode node,
            int start,
            int end,
            out object value)
        {
            value = null;
            var token = node.Tokens[start];
            var text = node.Content.Substring(token.Start, node.Tokens[end - 1].End - token.Start);
            switch (type.Kind)
            {
                case ScriptValueKind.Integer:
                    if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
                        value = integer;

                    break;
                case ScriptValueKind.Long:
                    if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var longValue))
                        value = longValue;

                    break;
                case ScriptValueKind.Float:
                    if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatValue))
                        value = floatValue;

                    break;
                case ScriptValueKind.Double:
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
                        value = doubleValue;

                    break;
                // Вид токена проверяет сопоставление, кроме значения с типом от другого параметра - проверка здесь
                case ScriptValueKind.Boolean:
                    if (end - start == 1 && token.Kind == TokenKind.Identifier && token.Text is "true" or "false")
                        value = token.Text == "true";

                    break;
                case ScriptValueKind.String:
                    if (end - start == 1 && token.Kind == TokenKind.String)
                        value = token.Text;

                    break;
                case ScriptValueKind.Enum:
                    value = ReadEnum(type.Enum, node.Tokens, start, end);
                    break;
                case ScriptValueKind.Section:
                    value = SectionRef.Parse(text);
                    break;
                case ScriptValueKind.Content:
                    return ResolveContent(type, node, token, out value);
            }

            if (value != null)
                return true;

            Error(node, token.Start, $"'{text}' is not a valid {type.Describe()}");
            return false;
        }

        private static object ReadEnum(ScriptEnum scriptEnum, List<Token> tokens, int start, int end)
        {
            foreach (var member in scriptEnum.Members)
            {
                if (end - start == 1 && tokens[start].Is(TokenKind.Identifier, member.Name))
                    return member.Value;

                var sequence = member.TokenSequence;
                if (sequence.Count != end - start)
                    continue;

                bool same = true;
                for (var i = 0; i < sequence.Count && same; i++)
                    same = tokens[start + i].SameAs(sequence[i]);

                if (same)
                    return member.Value;
            }

            return null;
        }

        private bool ResolveContent(ScriptValueType type, OutlineNode node, Token token, out object value)
        {
            value = null;
            if (m_Content == null)
            {
                Error(node, token.Start, $"{type.Type.Name} id '{token.Text}' cannot be resolved: no content resolver");
                return false;
            }

            if (m_Content.TryResolve(type.Type, token.Text, out value))
                return true;

            Error(node, token.Start, $"unknown {type.Type.Name} '{token.Text}'");
            return false;
        }

        /// <param name="name">Токен имени: <c>$имя</c> (<see cref="TokenKind.Variable"/>) или имя после <c>[узел].</c>.</param>
        /// <param name="owner">Узел владельца; null - <c>$имя</c>.</param>
        private bool ResolveVariable(
            ScriptValueType type,
            OutlineNode node,
            Token name,
            object owner,
            out object value)
        {
            value = null;
            var text = owner == null ? "$" + name.Text : "[...]." + name.Text;
            if (m_Variables == null)
            {
                Error(node, name.Start, $"variable '{text}' cannot be resolved: no variable resolver");
                return false;
            }

            if (m_Variables.TryResolve(name.Text, owner, type.Type, out value, out var error))
                return true;

            Error(node, name.Start, error ?? $"unknown variable '{text}'");
            return false;
        }

        // Содержимое скобок [start, end), не пустое (пустые - незаданный параметр) - вложенный кондишен или эвалуатор
        private object ParseNode(ScriptValueType type, OutlineNode node, int open, int end)
        {
            var tokens = node.Tokens;
            var start = open + 1;
            var close = end - 1;
            var candidates = type.Candidates;
            if (candidates.Count == 0)
            {
                Error(node, tokens[open].Start, $"no templates for {type.Type.Name}: brackets cannot be used here");
                return null;
            }

            var matcher = new LineMatcher();
            matcher.Reset(tokens, close, EndOfBrackets);
            foreach (var candidate in candidates)
                matcher.Match(candidate, candidate.Header, start);

            if (matcher.Matches.Count > 1)
            {
                Error(node, tokens[open].Start, DescribeAmbiguity(matcher.Matches));
                return null;
            }

            if (matcher.Matches.Count == 0)
            {
                if (!ReportLexicalErrors(node, tokens, start, close))
                {
                    var what = type.Kind switch
                    {
                        ScriptValueKind.Condition => "condition",
                        ScriptValueKind.Value => "expression",
                        _ => $"{type.ResultType.Name} expression",
                    };
                    var text = node.Content.Substring(tokens[open].Start, tokens[close].End - tokens[open].Start);
                    ReportMismatch(node, tokens, matcher.Furthest, close, matcher.Expected, $"{what} {text}");
                }

                return null;
            }

            var match = matcher.Matches[0];
            var instance = CreateInstance(match.Template, node, tokens[start].Start);
            if (instance == null)
                return null;

            CheckContext(match.Template, node, tokens[start].Start);
            Assign(instance, match, node);

            // Шаблон - из кандидатов типа: значение подходит всегда
            m_Registry.TryConvert(type, instance, out object value);
            return value;
        }

        private ScriptNode CreateInstance(ScriptTemplate template, OutlineNode node, int position)
        {
            try
            {
                return (ScriptNode)Activator.CreateInstance(template.Type);
            }
            catch (Exception exception)
            {
                Error(
                    node,
                    position,
                    $"cannot create '{template.Name}' ({template.Type.Name}): {exception.InnerException?.Message ?? exception.Message}");
                return null;
            }
        }

        private void CheckContext(ScriptTemplate template, OutlineNode node, int position)
        {
            if (ScriptSyntax.IsAllowed(template.Context, m_Kind))
                return;

            Error(node, position, template.Context == CommandContext.DialogOnly
                ? $"'{template.Name}' is allowed only in dialog files ({ScriptSyntax.DialogExtension})"
                : $"'{template.Name}' is not allowed in dialog files ({ScriptSyntax.DialogExtension})");
        }

#endregion


#region Errors

        private void Error(int line, int column, string message)
        {
            m_Errors.Add(new ScriptError(new ScriptLocation(m_FileId, line), column, message));
            m_HasLineError = true;
        }

        private void StructureError(int line, int column, string message)
        {
            var location = new ScriptLocation(m_FileId, line);
            m_Errors.Add(new ScriptError(location, column, message, ScriptErrorKind.Structure));
        }

        private ScriptError[] GetLineErrors(int firstErrorIndex)
        {
            return m_Errors.Skip(firstErrorIndex).Where(error => error.Kind == ScriptErrorKind.Line).ToArray();
        }

        // Ошибка в строке; position - индекс символа в коде строки
        private void Error(OutlineNode node, int position, string message)
        {
            Error(node.Line, node.Indent + position + 1, message);
        }

        // Незаданный параметр: position - индекс символа [ в коде строки
        private void ReportUnset(OutlineNode node, int position, string message)
        {
            var location = new ScriptLocation(m_FileId, node.Line);
            m_Errors.Add(new ScriptError(location, node.Indent + position + 1, message, ScriptErrorKind.UnsetParam));
            m_UnsetParamError ??= message;
        }

        private bool ReportLexicalErrors(OutlineNode node, List<Token> tokens, int start, int end)
        {
            for (var i = start; i < end; i++)
            {
                if (tokens[i].Kind != TokenKind.Error)
                    continue;

                Error(node, tokens[i].Start, tokens[i].Text);
                return true;
            }

            var open = new Stack<int>();
            for (var i = start; i < end; i++)
            {
                if (tokens[i].IsPunctuation("["))
                {
                    open.Push(i);
                }
                else if (tokens[i].IsPunctuation("]"))
                {
                    if (open.Count == 0)
                    {
                        Error(node, tokens[i].Start, "unmatched ']'");
                        return true;
                    }

                    open.Pop();
                }
            }

            if (open.Count == 0)
                return false;

            Error(node, tokens[open.Peek()].Start, "unclosed '['");
            return true;
        }

        private void ReportMismatch(
            OutlineNode node,
            List<Token> tokens,
            int furthest,
            int end,
            IReadOnlyList<string> expected,
            string subject)
        {
            var builder = new StringBuilder();
            builder.Append("cannot parse ").Append(subject).Append(": ");
            var position = furthest >= 0 && furthest < end ? tokens[furthest].Start : node.Content.Length;
            if (furthest >= 0 && furthest < end)
                builder.Append("unexpected '").Append(GetSource(node.Content, tokens[furthest])).Append('\'');
            else
                builder.Append("unexpected end");

            if (expected.Count > 0)
                builder.Append(", expected ").Append(string.Join(" or ", expected.Take(6)));

            Error(node, position, builder.ToString());
        }

        private static string DescribeAmbiguity(IReadOnlyList<LineMatch> matches)
        {
            var templates = matches.Select(m => m.Template).Distinct().ToArray();
            if (templates.Length == 1)
                return $"ambiguous: '{templates[0].Name}' (\"{templates[0].Text}\") matches in several ways";

            return "ambiguous: matches " + string.Join(", ", templates.Select(t => $"'{t.Name}' (\"{t.Text}\")"));
        }

        private static string GetSource(string content, Token token)
        {
            return content.Substring(token.Start, token.Length);
        }

#endregion
    }
}
