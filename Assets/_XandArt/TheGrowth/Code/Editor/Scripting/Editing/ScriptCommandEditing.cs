using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Scripting.Text;
using TheGrowth.EditorTools.Controls;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Правки списков команд: файл и место команды или списка (<see cref="ScriptPlace"/>) - в новый файл. Комментарии,
    /// неразобранные строки, заголовки <c>///</c> и ID строк едут вместе с командой. Правила для дерева - как у
    /// <see cref="ScriptTreeEditing"/>.
    /// </summary>
    public sealed class ScriptCommandEditing
    {
        private readonly ScriptProjectLanguage m_Language;
        private readonly ScriptFileKind m_Kind;

        public ScriptCommandEditing(ScriptProjectLanguage language, ScriptFileKind kind)
        {
            m_Language = language ?? throw new ArgumentNullException(nameof(language));
            m_Kind = kind;
        }

        private ScriptRegistry Registry => m_Language.Parser.Registry;

        private static List<Command> GetCommands(ScriptPlace list)
        {
            return new List<Command>((IEnumerable<Command>)list.GetValue() ?? Array.Empty<Command>());
        }

#region Lists

        /// <summary>
        /// Заменить несколько списков команд за один проход: копируются только команды, внутри которых список изменился.
        /// </summary>
        /// <param name="selected">Команда нового дерева или прежняя: если ее пришлось скопировать, выбирается копия.</param>
        private ScriptEdit Replace(
            ScriptFile file,
            Command selected,
            params ListChange[] changes)
        {
            var rest = changes.ToList();
            var copies = new Dictionary<Command, Command>();
            var sections = new List<ScriptSection>();
            foreach (var section in file.Sections)
            {
                var commands = Rebuild(section, null, section.Commands, rest, copies);
                bool isSame = ReferenceEquals(commands, section.Commands);
                sections.Add(isSame ? section : new ScriptSection(section.Name, commands, section.Title));
            }

            // Список, до которого не дошли, пропал бы вместе с командами
            if (rest.Count > 0)
                throw new ArgumentException("The place is not in the file or is inside of a removed command", nameof(changes));

            if (selected != null && copies.TryGetValue(selected, out Command copy))
                selected = copy;

            return new ScriptEdit(new ScriptFile(file.Id, sections, file.Properties), selected);
        }

        private IReadOnlyList<Command> Rebuild(
            object parent,
            ScriptParam param,
            IReadOnlyList<Command> commands,
            List<ListChange> rest,
            Dictionary<Command, Command> copies)
        {
            var index = rest.FindIndex(change => change.List.Parent == parent && change.List.Param == param);
            bool isChanged = index >= 0;
            var source = isChanged ? rest[index].Commands : commands;
            if (isChanged)
                rest.RemoveAt(index);

            var result = new List<Command>();
            foreach (var command in source ?? Array.Empty<Command>())
            {
                var rebuilt = Rebuild(command, rest, copies);
                isChanged |= rebuilt != command;
                result.Add(rebuilt);
            }

            return isChanged ? result : commands;
        }

        private Command Rebuild(
            Command command,
            List<ListChange> rest,
            Dictionary<Command, Command> copies)
        {
            var result = command;
            foreach (var param in GetBlocks(command))
            {
                var commands = (IReadOnlyList<Command>)param.Field.GetValue(command);
                var rebuilt = Rebuild(command, param, commands, rest, copies);
                if (ReferenceEquals(rebuilt, commands))
                    continue;

                if (result == command)
                {
                    result = (Command)command.Clone();
                    copies.Add(command, result);
                }

                result.SetValue(param, rebuilt);
            }

            return result;
        }

        // Блоки команды; у комментария и неразобранной строки шаблона нет
        private IEnumerable<ScriptParam> GetBlocks(Command command)
        {
            var template = Registry.ChooseTemplate(command);
            return template != null ? template.Params.Where(param => param.IsBlock) : Array.Empty<ScriptParam>();
        }

        private IEnumerable<Command> GetAll(IEnumerable<Command> commands)
        {
            foreach (var command in commands ?? Array.Empty<Command>())
            {
                yield return command;
                foreach (var param in GetBlocks(command))
                {
                    foreach (var child in GetAll((IEnumerable<Command>)param.Field.GetValue(command)))
                        yield return child;
                }
            }
        }

#endregion


#region Adding

        // Новая команда по шаблону; index - место в списке list
        public ScriptEdit Create(ScriptFile file, ScriptPlace list, int index, ScriptTemplate template)
        {
            var command = (Command)new ScriptTreeEditing(m_Language).CreateNode(template);
            return Insert(file, list, index, new[] { command });
        }

        // ID строки, который в файле уже есть, у вставленной команды снимается: по нему ищут одну строку
        public ScriptEdit Insert(ScriptFile file, ScriptPlace list, int index, IReadOnlyList<Command> commands)
        {
            var ids = GetLineIds(file);
            var added = commands.Select(command => Copy(command, ids)).ToList();
            var result = GetCommands(list);
            result.InsertRange(index, added);
            return Replace(file, added.LastOrDefault(), new ListChange(list, result));
        }

        // Копия сразу под командой, без ID строк
        public ScriptEdit Duplicate(ScriptFile file, ScriptPlace place)
        {
            var command = (Command)place.GetValue();
            return Insert(file, place.GetList(), place.Index.Value + 1, new[] { command });
        }

        private HashSet<string> GetLineIds(ScriptFile file)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var command in file.Sections.SelectMany(section => GetAll(section.Commands)))
            {
                if (command.LineId != null)
                    ids.Add(command.LineId);

                if (command is BrokenCommand broken)
                    ids.UnionWith(broken.Text.Split('\n').Select(GetLineId).Where(id => id != null));
            }

            return ids;
        }

        // ID в исходной строке, как его читает парсер: у комментария ID нет
        private static string GetLineId(string line)
        {
            bool isComment = line.TrimStart().StartsWith(ScriptSyntax.CommentPrefix, StringComparison.Ordinal);
            return !isComment && ScriptSyntax.TryGetLineId(line, out string id, out _) ? id : null;
        }

        /// <summary>
        /// Копия команды со всеми вложенными. Места в файле (<see cref="Command.Location"/>) у нее нет: это другая команда.
        /// </summary>
        /// <param name="ids">Занятые ID строк; ID копии добавляются.</param>
        private Command Copy(Command command, HashSet<string> ids)
        {
            var copy = command is BrokenCommand broken
                ? new BrokenCommand(CopyText(broken.Text, ids), broken.Errors) { Title = broken.Title }
                : (Command)command.Clone();
            copy.Location = default;
            if (copy.LineId != null && !ids.Add(copy.LineId))
                copy.LineId = null;

            foreach (var param in GetBlocks(command))
            {
                var commands = (IEnumerable<Command>)param.Field.GetValue(command) ?? Array.Empty<Command>();
                copy.SetValue(param, commands.Select(child => Copy(child, ids)).ToList());
            }

            return copy;
        }

        private static string CopyText(string text, HashSet<string> ids)
        {
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var id = GetLineId(lines[i]);
                if (id == null || ids.Add(id))
                    continue;

                ScriptSyntax.TryGetLineId(lines[i], out _, out int length);
                lines[i] = lines[i].Substring(0, length);
            }

            return string.Join("\n", lines);
        }

#endregion


#region Moving

        // Внутрь самой команды нельзя
        public static bool CanMove(ScriptPlace place, ScriptPlace list)
        {
            return !list.IsInside(place);
        }

        /// <summary>Перенести команду вместе с заголовком и вложенными блоками.</summary>
        /// <param name="list">Куда: список того же файла.</param>
        /// <param name="index">Место в списке, пока команда стоит на прежнем: 0 - перед первой.</param>
        public ScriptEdit Move(ScriptFile file, ScriptPlace place, ScriptPlace list, int index)
        {
            if (!CanMove(place, list))
                throw new ArgumentException("A command cannot be moved inside of itself", nameof(list));

            var command = (Command)place.GetValue();
            var source = place.GetList();
            var from = place.Index.Value;
            var commands = GetCommands(source);
            commands.RemoveAt(from);
            if (source.Equals(list))
            {
                commands.Insert(RowReorderTool.GetTargetIndex(from, index), command);
                return Replace(file, command, new ListChange(source, commands));
            }

            var target = GetCommands(list);
            target.Insert(index, command);
            return Replace(file, command, new ListChange(source, commands), new ListChange(list, target));
        }

        // Выбирается следующая команда, затем предыдущая, затем внешняя
        public ScriptEdit Delete(ScriptFile file, ScriptPlace place)
        {
            var index = place.Index.Value;
            var commands = GetCommands(place.GetList());
            commands.RemoveAt(index);
            var selected = commands.Count > 0
                ? commands[Math.Min(index, commands.Count - 1)]
                : place.Container?.GetNode() as Command;
            return Replace(file, selected, new ListChange(place.GetList(), commands));
        }

        // Заголовок блока ///; пустой - убрать
        public ScriptEdit SetTitle(ScriptFile file, ScriptPlace place, string title)
        {
            var command = (Command)((Command)place.GetValue()).Clone();
            command.Title = ScriptSectionEditing.NormalizeTitle(title);
            var commands = GetCommands(place.GetList());
            commands[place.Index.Value] = command;
            return Replace(file, command, new ListChange(place.GetList(), commands));
        }

#endregion


#region Text

        // Команда с заголовком и вложенными блоками: для буфера обмена
        public string Print(ScriptPlace place)
        {
            return m_Language.Printer.PrintCommand((Command)place.GetValue());
        }

        // Закомментировать: по комментарию на строку, вместе с заголовком и вложенными блоками
        public ScriptEdit CommentOut(ScriptFile file, ScriptPlace place)
        {
            var lines = Print(place).TrimEnd('\n').Split('\n');
            var comments = lines.Select(line => new Comment { Text = line.Length > 0 ? " " + line : string.Empty }).ToList();
            var commands = GetCommands(place.GetList());
            commands.RemoveAt(place.Index.Value);
            commands.InsertRange(place.Index.Value, comments);
            return Replace(file, comments[0], new ListChange(place.GetList(), commands));
        }

        /// <summary>
        /// Вернуть команду, строка которой закомментирована на месте: соседние комментарии - ее заголовок, вложенные блоки и
        /// else - возвращаются вместе с ней. false - текст не разбирается, причина в <paramref name="error"/>: команда с
        /// блоками возвращается только целиком.
        /// </summary>
        public bool TryUncomment(ScriptFile file, ScriptPlace place, out ScriptEdit edit, out string error)
        {
            edit = null;
            var list = place.GetList();
            var commands = GetCommands(list);
            var index = place.Index.Value;
            var first = index;
            while (first > 0 && commands[first - 1] is Comment)
                first--;

            // Сначала - внешняя команда, в которой эта строка вложена
            for (; first <= index; first++)
            {
                var last = FindLastLine(commands, first);
                if (last < index)
                    continue;

                bool isWhole = HasBlocks(ParseComments(commands, first, FindHeader(commands, first), out _));
                do
                {
                    var command = ParseComments(commands, first, last, out error);
                    if (command == null)
                        continue;

                    command = Copy(command, GetLineIds(file));
                    commands.RemoveRange(first, last - first + 1);
                    commands.Insert(first, command);
                    edit = Replace(file, command, new ListChange(list, commands));
                    return true;
                }
                while (!isWhole && --last >= index);

                if (isWhole)
                    return false;
            }

            ParseComments(commands, index, index, out error);
            return false;
        }

        // Одна команда из комментариев first..last; null - не разбирается, причина в error
        private Command ParseComments(List<Command> commands, int first, int last, out string error)
        {
            var lines = commands.GetRange(first, last - first + 1).Select(comment => ((Comment)comment).Text);
            var text = string.Join("\n", lines);
            if (!m_Language.Parser.TryParseCommands(m_Kind, text, out IReadOnlyList<Command> parsed, out error))
                return null;

            if (parsed.Count == 1 && parsed[0] is not Comment)
                return parsed[0];

            error = "the comment is not a whole command";
            return null;
        }

        private bool HasBlocks(Command command)
        {
            return command != null && GetBlocks(command).Any();
        }

        // Строка самой команды: под заголовком /// - следующая
        private static int FindHeader(IReadOnlyList<Command> commands, int first)
        {
            var text = ((Comment)commands[first]).Text;
            bool hasNext = first + 1 < commands.Count && commands[first + 1] is Comment;
            return hasNext && ScriptSyntax.IsTitle(text.TrimStart()) ? first + 1 : first;
        }

        // Последний комментарий, который может быть частью команды со строки first: вложенные строки и продолжения; -1 - нет
        private int FindLastLine(IReadOnlyList<Command> commands, int first)
        {
            var text = ((Comment)commands[first]).Text;
            if (string.IsNullOrWhiteSpace(text))
                return -1;

            var indent = GetIndent(text);
            var last = first;
            var header = FindHeader(commands, first);
            for (var i = first + 1; i < commands.Count && commands[i] is Comment comment; i++)
            {
                // Пустая строка - часть команды, если команда продолжается под ней
                if (string.IsNullOrWhiteSpace(comment.Text))
                    continue;

                var lineIndent = GetIndent(comment.Text);
                bool isHeader = i == header && lineIndent == indent;

                // Один пробел - разница между "// x" и "//x", а не вложенность
                bool isNested = lineIndent > indent + 1;
                if (!isNested && !isHeader && !(lineIndent >= indent && IsContinuation(comment.Text)))
                    break;

                last = i;
            }

            return last;
        }

        private static int GetIndent(string text)
        {
            return text.Length - text.TrimStart(' ').Length;
        }

        private bool IsContinuation(string line)
        {
            var tokens = Tokenizer.Tokenize(line.Trim());
            return tokens.Count > 0 && Registry.TryGetContinuationOwner(tokens[0], out _);
        }

#endregion

        private readonly struct ListChange
        {
            public readonly ScriptPlace List;
            public readonly IReadOnlyList<Command> Commands;

            public ListChange(ScriptPlace list, IReadOnlyList<Command> commands)
            {
                List = list;
                Commands = commands;
            }
        }
    }
}
