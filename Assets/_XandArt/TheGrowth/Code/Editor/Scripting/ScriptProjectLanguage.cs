using System;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.EditorTools.Content;

namespace TheGrowth.EditorTools.Scripting
{
    // Язык скриптов в редакторе: парсер и принтер с одними резолверами, теги
    public sealed class ScriptProjectLanguage
    {
        /// <param name="blocker">Почему дерево нельзя ни показать, ни записать; null - можно.</param>
        public ScriptProjectLanguage(ScriptParser parser, TagCatalog tags = null, string blocker = null)
        {
            Parser = parser ?? throw new ArgumentNullException(nameof(parser));
            Printer = new ScriptPrinter(parser.Registry, parser.Content, parser.Variables);
            Tags = tags ?? new TagCatalog(Array.Empty<TagDeclarations>());
            Blocker = blocker;
        }

        public ScriptParser Parser { get; }

        public ScriptPrinter Printer { get; }

        public TagCatalog Tags { get; }

        public string Blocker { get; }

        /// <summary>
        /// Язык по реестру контента проекта (<see cref="ContentRegistryBuilder.RegistryPath"/>). Реестр команд с ошибками - null
        /// и <paramref name="error"/>. Реестра контента нет или в нём пропавшие ссылки - <see cref="Blocker"/>: заглушки
        /// разбирают ID и переменные в null, дерево было бы неполным, а печать стёрла бы их (<c>[?]</c>).
        /// </summary>
        public static ScriptProjectLanguage ForProject(out string error)
        {
            var registry = ScriptImportValidator.GetRegistry(out error);
            if (registry == null)
                return null;

            const string path = ContentRegistryBuilder.RegistryPath;
            var content = ScriptImportValidator.GetContentResolver(path, out string warning);
            var variables = ScriptImportValidator.GetVariableResolver(path, out string variablesWarning);
            var parser = new ScriptParser(registry, content, variables);
            return new ScriptProjectLanguage(parser, ContentCatalogTool.LoadTags(), warning ?? variablesWarning);
        }
    }
}
