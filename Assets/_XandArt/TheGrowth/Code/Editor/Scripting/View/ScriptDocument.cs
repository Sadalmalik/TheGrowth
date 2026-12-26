using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Файл скрипта для показа: свойства и секции блоками строк. Дерево не построить (<see cref="Blocker"/>) - только исходный
    /// текст. От UI Toolkit не зависит.
    /// </summary>
    public sealed class ScriptDocument
    {
        private const string StructureBlocker =
            "The file structure has errors: the script is shown as text. Fix it in an external editor.";

        private ScriptDocument(
            string fileId,
            string text,
            string blocker,
            ScriptFile file,
            IReadOnlyList<ScriptError> errors,
            IReadOnlyList<ScriptSectionBlock> sections)
        {
            FileId = fileId;
            Text = text;
            Blocker = blocker;
            File = file;
            Errors = errors;
            Sections = sections;
        }

        public string FileId { get; }

        public string Text { get; }

        // Почему вместо дерева исходный текст; null - дерево есть
        public string Blocker { get; }

        // null - есть Blocker
        public ScriptFile File { get; }

        public IReadOnlyList<ScriptError> Errors { get; }

        // Свойства, затем секции - как печатает принтер
        public IReadOnlyList<ScriptSectionBlock> Sections { get; }

        public static ScriptDocument Create(ScriptProjectLanguage language, string fileId, ScriptFileKind kind, string text)
        {
            var result = language.Parser.Parse(fileId, kind, text);
            var blocker = language.Blocker ?? (result.IsWritable ? null : StructureBlocker);
            if (blocker != null)
                return CreateBlocked(fileId, text, blocker, result.Errors);

            var sections = new ScriptDocumentBuilder(language).Build(result.File);
            return new ScriptDocument(fileId, text, null, result.File, result.Errors, sections);
        }

        // Дерево после правки, еще не записанное: места блоков - как в файле, который из него напечатают
        internal static ScriptDocument FromTree(ScriptProjectLanguage language, ScriptFile file)
        {
            var sections = new ScriptDocumentBuilder(language).Build(file);
            return new ScriptDocument(file.Id, string.Empty, null, file, Array.Empty<ScriptError>(), sections);
        }

        // Без дерева: исходный текст и причина
        public static ScriptDocument CreateBlocked(
            string fileId,
            string text,
            string blocker,
            IReadOnlyList<ScriptError> errors = null)
        {
            errors ??= Array.Empty<ScriptError>();
            return new ScriptDocument(fileId, text, blocker, null, errors, Array.Empty<ScriptSectionBlock>());
        }

        public IEnumerable<ScriptBlock> GetBlocks()
        {
            return Sections.SelectMany(section => section.GetBlocks());
        }

        // Блок по Path, а если его нет - ближайший, внутри которого он был бы; null - нет и такого
        public ScriptBlock FindBlock(string path)
        {
            var blocks = GetBlocks().ToList();
            while (!string.IsNullOrEmpty(path))
            {
                var block = blocks.Find(item => item.Path == path);
                if (block != null)
                    return block;

                path = path.Substring(0, Math.Max(path.LastIndexOf('/'), 0));
            }

            return null;
        }

        // Блок, который выбирает правка; null - никакой
        internal ScriptBlock FindBlock(ScriptEdit edit)
        {
            return edit.Selected != null
                ? GetBlocks().FirstOrDefault(block => block.Command == edit.Selected)
                : FindBlock(edit.SelectedPath);
        }

        // Первая строка с незаданным параметром или неразобранная; null - нет
        public ScriptRow FindFirstError()
        {
            return GetBlocks().SelectMany(block => block.Rows).FirstOrDefault(row => row.HasError);
        }
    }
}
