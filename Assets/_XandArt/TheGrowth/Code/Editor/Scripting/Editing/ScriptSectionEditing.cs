using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    // Правки набора секций и свойств файла: файл - в новый файл
    public sealed class ScriptSectionEditing
    {
        private readonly ScriptProjectLanguage m_Language;

        public ScriptSectionEditing(ScriptProjectLanguage language)
        {
            m_Language = language;
        }

        // Заголовок одной строкой; null - заголовка нет
        internal static string NormalizeTitle(string title)
        {
            return string.IsNullOrWhiteSpace(title) ? null : title.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        // Почему секцию с таким именем не добавить; null - можно
        public static string GetNameError(ScriptFile file, string name)
        {
            if (!ScriptSyntax.IsIdentifier(name))
                return "Use letters, digits and '_', starting with a letter";

            return file.TryGetSection(name, out _) ? $"Section '{name}' already exists" : null;
        }

        // Пустая секция в конце файла
        public ScriptEdit AddSection(ScriptFile file, string name)
        {
            var sections = file.Sections.Append(new ScriptSection(name, null));
            return new ScriptEdit(new ScriptFile(file.Id, sections, file.Properties));
        }

        // Незаданное свойство после остальных свойств
        public ScriptEdit AddProperty(ScriptFile file, string name)
        {
            var property = new ScriptTreeEditing(m_Language).CreateUnsetProperty(name);
            var changed = new ScriptFile(file.Id, file.Sections, file.Properties.Append(property));
            return new ScriptEdit(changed, $"{name} {ScriptSyntax.PropertyArrow}/0");
        }

        // Секция вместе с командами или свойство
        public ScriptEdit Delete(ScriptFile file, ScriptSectionBlock section)
        {
            var sections = file.Sections.Where(item => item != section.Section);
            var properties = file.Properties.Where(item => item != section.Property);
            return new ScriptEdit(new ScriptFile(file.Id, sections, properties));
        }

        /// <summary>Заголовок <c>///</c> секции или свойства; пустой - убрать.</summary>
        /// <param name="selectedPath">Выбранный блок: он остается выбранным.</param>
        public ScriptEdit SetTitle(ScriptFile file, ScriptSectionBlock section, string title, string selectedPath)
        {
            title = NormalizeTitle(title);
            IEnumerable<ScriptSection> sections = file.Sections;
            IEnumerable<ScriptProperty> properties = file.Properties;
            if (section.Section is { } source)
                sections = sections.Select(item => item == source ? new ScriptSection(item.Name, item.Commands, title) : item);
            else
                properties = properties.Select(item => item == section.Property ? CopyWithTitle(item, title) : item);

            return new ScriptEdit(new ScriptFile(file.Id, sections, properties), selectedPath);
        }

        private static ScriptProperty CopyWithTitle(ScriptProperty property, string title)
        {
            if (property.BrokenText != null)
                return new ScriptProperty(property.Name, property.BrokenText, property.Errors, property.Location, title);

            return new ScriptProperty(
                property.Name,
                property.Value,
                property.Location,
                title,
                property.IsUnset,
                property.UnsetParamError);
        }
    }
}
