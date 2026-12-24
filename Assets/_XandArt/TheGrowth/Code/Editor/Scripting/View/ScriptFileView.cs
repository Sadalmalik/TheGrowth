using System;
using System.IO;
using System.Linq;
using System.Text;
using TheGrowth.Core.Content;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Файл скрипта в инспекторе: шапка (имя, счётчик ошибок, открыть файл) и <see cref="ScriptView"/>. Встраивается в любой
    /// инспектор UI Toolkit. Файл на диске и набор ID контента проверяются раз в <see cref="CheckInterval"/> мс: изменились -
    /// редактор рисуется заново, свёрнутость и выбор остаются.
    /// </summary>
    public sealed class ScriptFileView : VisualElement
    {
        private const long CheckInterval = 500;

        private readonly string m_Path;
        private readonly ScriptFileKind m_Kind;
        private readonly Button m_Errors;
        private DateTime m_WriteTime;
        private Hash128 m_Dependencies;

        /// <param name="assetPath">Файл <c>.script</c> или <c>.dialog</c> (<c>Assets/...</c>).</param>
        public ScriptFileView(string assetPath)
        {
            m_Path = assetPath;
            ScriptSyntax.TryGetFileKind(Path.GetExtension(assetPath), out m_Kind);
            ScriptView.AddStyles(this);
            AddToClassList("script-file");

            m_Errors = new Button(() => View.GoToFirstError());
            m_Errors.AddToClassList("script-file__errors");
            Add(CreateHeader());
            View.AddToClassList("script-file__view");
            View.LinkOpened += OpenSection;
            Add(View);

            Check();
            schedule.Execute(Check).Every(CheckInterval);
        }

        // Файл нарисован заново: View.Document другой
        public event Action Refreshed;

        public ScriptView View { get; } = new ScriptView();

        // Файл изменили или по ссылке из другого файла перешли к его секции (этот редактор мог быть уже открыт)
        internal void Check()
        {
            Refresh();
            if (View.State.TargetSection is not { } target)
                return;

            View.State.TargetSection = null;
            View.GoToSection(target);
        }

        // Перечитать файл, если он или набор ID контента изменились; true - нарисован заново
        public bool Refresh()
        {
            var writeTime = File.GetLastWriteTimeUtc(m_Path);
            var dependencies = AssetDatabase.GetAssetDependencyHash(m_Path);
            if (View.Document != null && writeTime == m_WriteTime && dependencies == m_Dependencies)
                return false;

            string text;
            try
            {
                text = File.Exists(m_Path) ? File.ReadAllText(m_Path, Encoding.UTF8) : null;
            }
            catch (IOException) when (View.Document != null)
            {
                // Файл еще пишут: следующая проверка прочитает
                return false;
            }

            m_WriteTime = writeTime;
            m_Dependencies = dependencies;
            var language = ScriptProjectLanguage.ForProject(out string error);
            var document = CreateDocument(language, text, error);
            if (IsSame(View.Document, document))
                return false;

            View.Show(document, language?.Tags);
            ShowErrorCount(document);
            Refreshed?.Invoke();
            return true;
        }

        private ScriptDocument CreateDocument(ScriptProjectLanguage language, string text, string error)
        {
            var fileId = ScriptParser.GetFileId(m_Path);
            if (text == null)
                return ScriptDocument.CreateBlocked(fileId, string.Empty, $"File not found: {m_Path}");

            return language != null
                ? ScriptDocument.Create(language, fileId, m_Kind, text)
                : ScriptDocument.CreateBlocked(fileId, text, $"The script registry is invalid:\n{error}");
        }

        // Время записи меняет и переимпорт, и сохранение без правок: рисовать заново нечего
        private static bool IsSame(ScriptDocument a, ScriptDocument b)
        {
            return a != null
                && a.Text == b.Text
                && a.Blocker == b.Blocker
                && a.Errors.Select(error => error.ToString()).SequenceEqual(b.Errors.Select(error => error.ToString()));
        }

        private VisualElement CreateHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("script-file__header");
            var title = new Label("Script");
            title.AddToClassList("script-file__title");
            header.Add(title);
            var file = new Label(Path.GetFileName(m_Path)) { tooltip = m_Path };
            file.AddToClassList("script-file__name");
            header.Add(file);
            header.Add(m_Errors);

            var open = new Button(OpenFile) { text = "Open file", tooltip = "Open in the external editor" };
            open.AddToClassList("script-file__open");
            header.Add(open);
            return header;
        }

        private void ShowErrorCount(ScriptDocument document)
        {
            var count = document.Errors.Count;
            bool hasErrors = count > 0;
            m_Errors.text = hasErrors ? $"● {count} {(count == 1 ? "error" : "errors")} ›" : "no errors";
            m_Errors.tooltip = hasErrors ? "Go to the first error" : string.Empty;
            m_Errors.SetEnabled(hasErrors);
            m_Errors.EnableInClassList("script-file__errors--any", hasErrors);
            m_Errors.EnableInClassList("growth-hidden", !hasErrors && document.Blocker != null);
        }

        // Во внешнем редакторе, на строке выбранной команды или свойства
        private void OpenFile()
        {
            var block = View.Selected;
            while (block is { Command: null, Parent: { } parent })
                block = parent;

            var location = block?.Command?.Location ?? block?.Section.Property?.Location ?? default;
            AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(m_Path), Math.Max(location.Line, 1));
        }

        // Секция другого файла: выбрать его в Project, его редактор прокрутит себя к секции
        private static void OpenSection(SectionRef target)
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            if (registry == null || !registry.TryGetScript(target.File, out ScriptFileEntry entry) || entry.Text == null)
            {
                Debug.LogWarning($"[Scripts] '{target}': script file '{target.File}' is not found in the content registry");
                return;
            }

            new ScriptViewState(target.File).TargetSection = target.Section;
            Selection.activeObject = entry.Text;
            EditorGUIUtility.PingObject(entry.Text);
        }
    }
}
