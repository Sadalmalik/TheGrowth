using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Текст файла скрипта после правки: каноническая печать дерева с проверкой. Когда писать нельзя совсем -
    /// <see cref="ScriptProjectLanguage.Blocker"/>.
    /// </summary>
    public sealed class ScriptEditing
    {
        private readonly ScriptProjectLanguage m_Language;

        public ScriptEditing(ScriptProjectLanguage language)
        {
            m_Language = language ?? throw new ArgumentNullException(nameof(language));
        }

        /// <summary>
        /// Каноническая печать дерева после правки (<see cref="ScriptTreeEditing"/>), проверенная разбором: текст читается
        /// обратно в то же дерево, неразобранные строки те же. Иначе текста нет (<see cref="ScriptCanonicalText.IsValid"/>),
        /// причина - первая из ошибок: такой файл потерял бы часть скрипта.
        /// </summary>
        public ScriptCanonicalText Print(ScriptFile file, ScriptFileKind kind)
        {
            var text = m_Language.Printer.Print(file);
            var result = m_Language.Parser.Parse(file.Id, kind, text);
            bool isSame = result.IsWritable
                && GetBrokenTexts(result.File).SequenceEqual(GetBrokenTexts(file))
                && m_Language.Printer.Print(result.File) == text;
            if (isSame)
                return new ScriptCanonicalText(text, result.Errors);

            // Ошибки строк, сломанных до правки, ни при чем
            var old = new HashSet<string>(GetBrokenErrors(file));
            var errors = result.Errors
                .Where(error => error.Kind != ScriptErrorKind.UnsetParam && !old.Contains(error.Message))
                .ToList();
            if (errors.Count == 0)
            {
                const string message = "'else' or a nested line would join the broken line above it";
                errors.Add(new ScriptError(new ScriptLocation(file.Id, 0), 0, message));
            }

            return new ScriptCanonicalText(null, errors);
        }

        private IEnumerable<string> GetBrokenTexts(ScriptFile file)
        {
            var commands = file.Sections.SelectMany(section => GetBroken(section.Commands)).Select(command => command.Text);
            var properties = file.Properties.Select(property => property.BrokenText).Where(text => text != null);
            return properties.Concat(commands);
        }

        private IEnumerable<string> GetBrokenErrors(ScriptFile file)
        {
            var commands = file.Sections.SelectMany(section => GetBroken(section.Commands));
            return file.Properties
                .SelectMany(property => property.Errors)
                .Concat(commands.SelectMany(command => command.Errors))
                .Select(error => error.Message);
        }

        private IEnumerable<BrokenCommand> GetBroken(IEnumerable<Command> commands)
        {
            foreach (var command in commands)
            {
                if (command is BrokenCommand broken)
                    yield return broken;

                var template = m_Language.Parser.Registry.ChooseTemplate(command);
                if (template == null)
                    continue;

                var blocks = template.Params
                    .Where(param => param.IsBlock)
                    .Select(param => param.Field.GetValue(command))
                    .OfType<IEnumerable<Command>>();
                foreach (var item in blocks.SelectMany(GetBroken))
                    yield return item;
            }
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
