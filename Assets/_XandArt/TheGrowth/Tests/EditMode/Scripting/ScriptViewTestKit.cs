using System.IO;
using System.Linq;
using System.Text;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Scripting;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Редактор скриптов на языке проекта: файлы контента и текст в тесте
    public static class ScriptViewTestKit
    {
        private static ScriptProjectLanguage m_Language;

        public static ScriptProjectLanguage Language => m_Language ??= ScriptProjectLanguage.ForProject(out _);

        public static string[] GetContentPaths()
        {
            var folder = $"{ContentRegistryBuilder.ContentRoot}/Content";
            return Directory
                .GetFiles(folder, $"*{ScriptSyntax.ScriptExtension}", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => path)
                .ToArray();
        }

        public static ScriptDocument Create(string text, string fileId = "test")
        {
            return ScriptDocument.Create(Language, fileId, ScriptFileKind.Script, text);
        }

        // Строки как на экране, если развернуть все: отступ - 2 пробела на линию блока
        public static string Dump(ScriptDocument document)
        {
            var builder = new StringBuilder();
            foreach (var section in document.Sections)
            {
                AppendLine(builder, 0, section.Title != null ? $"{section.Key} — {section.Title}" : section.Key);
                foreach (var block in section.Group.Blocks)
                    Append(builder, 1, block);
            }

            return builder.ToString();
        }

        private static void Append(StringBuilder builder, int depth, ScriptBlock block)
        {
            if (block.IsIndented)
                depth++;

            if (block.Title != null)
                AppendLine(builder, depth++, $"▾ {block.Title}");

            if (block.Lead != null)
                Append(builder, depth, block.Lead);

            foreach (var row in block.Rows)
            {
                AppendLine(builder, depth, row.Text);
                foreach (var child in row.Groups.SelectMany(group => group.Blocks))
                    Append(builder, depth + 1, child);
            }
        }

        private static void AppendLine(StringBuilder builder, int depth, string text)
        {
            builder.Append(' ', depth * 2).Append(text).Append('\n');
        }
    }
}
