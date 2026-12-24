using System;
using System.IO;
using System.Linq;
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
    /// редактор рисуется заново, свёрнутость и выбор остаются. Правки - <see cref="Edit"/>.
    /// </summary>
    public sealed class ScriptFileView : VisualElement
    {
        private const long CheckInterval = 500;

        private readonly string m_Path;
        private readonly ScriptFileKind m_Kind;
        private readonly Button m_Errors;
        private readonly HelpBox m_Message = new HelpBox();
        private readonly ScriptFileHistory m_History;
        private DateTime m_WriteTime;
        private Hash128 m_Dependencies;
        private string m_EditError;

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
            m_Message.AddToClassList("script-file__message");
            Add(m_Message);
            View.AddToClassList("script-file__view");
            View.LinkOpened += OpenSection;
            Add(View);

            m_History = ScriptFileHistory.Get(assetPath);
            Input = new ScriptInputHost(View);
            var values = new ScriptValueEditing(this, m_Kind);
            _ = new ScriptLineEditing(this, m_Kind, values);
            RegisterCallback<AttachToPanelEvent>(_ => HandleAttached());
            RegisterCallback<DetachFromPanelEvent>(_ => HandleDetached());

            Check();
            schedule.Execute(Check).Every(CheckInterval);
        }

        // Файл нарисован заново: View.Document другой
        public event Action Refreshed;

        public ScriptView View { get; } = new ScriptView();

        // Список выбора и поле ввода: общие для правки значений и строк
        internal ScriptInputHost Input { get; }

        // null - реестр команд с ошибками
        public ScriptProjectLanguage Language { get; private set; }

        private void HandleAttached()
        {
            m_History.Changed += HandleWritten;
            if (View.State.TakeFocus())
                View.schedule.Execute(View.Focus);
        }

        private void HandleDetached()
        {
            m_History.Changed -= HandleWritten;
            Input.Close();
        }

        // Файл изменили или по ссылке из другого файла перешли к его секции (этот редактор мог быть уже открыт)
        internal void Check()
        {
            Refresh();
            UpdateAccess();
            if (View.State.TargetSection is not { } target)
                return;

            View.State.TargetSection = null;
            View.GoToSection(target);
        }

        // Перечитать файл, если он или набор ID контента изменились; true - нарисован заново
        public bool Refresh()
        {
            return Refresh(canWait: false);
        }

        /// <param name="canWait">Файл занят - подождать; иначе его прочитает следующая проверка.</param>
        private bool Refresh(bool canWait)
        {
            var writeTime = File.GetLastWriteTimeUtc(m_Path);
            var dependencies = AssetDatabase.GetAssetDependencyHash(m_Path);
            if (View.Document != null && writeTime == m_WriteTime && dependencies == m_Dependencies)
                return false;

            if (!canWait && View.Document != null && ScriptFileTool.IsLocked(m_Path))
                return false;

            var text = ScriptFileTool.Read(m_Path, out string readError, out bool isBusy);
            if (isBusy && View.Document != null)
                return false;

            // Не прочитан при открытии: время не запоминается, следующая проверка прочитает
            m_WriteTime = isBusy ? default : writeTime;
            m_Dependencies = dependencies;
            Language = ScriptProjectLanguage.ForProject(out string error);
            if (text != null)
                m_History.Sync(text);

            var document = text != null
                ? CreateDocument(text, error)
                : ScriptDocument.CreateBlocked(ScriptParser.GetFileId(m_Path), string.Empty, readError);
            if (IsSame(View.Document, document))
                return false;

            m_EditError = null;
            Input.Close();
            View.Show(document, Language?.Tags);
            ShowErrorCount(document);
            UpdateAccess();
            Refreshed?.Invoke();
            return true;
        }

        private ScriptDocument CreateDocument(string text, string error)
        {
            var fileId = ScriptParser.GetFileId(m_Path);
            return Language != null
                ? ScriptDocument.Create(Language, fileId, m_Kind, text)
                : ScriptDocument.CreateBlocked(fileId, text, $"The script registry is invalid:\n{error}");
        }

#region Editing

        /// <summary>
        /// Изменить скрипт и записать файл одним шагом Undo: каноническая печать, переимпорт. false - файл прежний, причина - под
        /// шапкой: Play, файл изменен снаружи (он показан заново, места <paramref name="change"/> - от прежнего дерева),
        /// результат не читается обратно.
        /// </summary>
        /// <param name="undoName">Шаг в меню Edit.</param>
        /// <param name="selectedPath">Блок для выбора после правки (<see cref="ScriptBlock.Path"/>); нет его - внешний.</param>
        /// <param name="change">Правка дерева (<see cref="ScriptTreeEditing"/>): исходный файл не меняет.</param>
        public bool Edit(string undoName, string selectedPath, Func<ScriptFile, ScriptFile> change)
        {
            return Edit(undoName, script => new ScriptEdit(change(script), selectedPath));
        }

        // То же; блок для выбора называет сама правка
        public bool Edit(string undoName, Func<ScriptFile, ScriptEdit> change)
        {
            ShowError(GetEditError(undoName, change));
            return m_EditError == null;
        }

        // Почему правки нет - под шапкой до следующей правки; null - убрать
        internal void ShowError(string error)
        {
            m_EditError = error;
            UpdateAccess();
        }

        private string GetEditError(string undoName, Func<ScriptFile, ScriptEdit> change)
        {
            var blocker = ScriptFileHistory.GetPlayModeBlocker() ?? View.Document.Blocker;
            if (blocker != null)
                return blocker;

            if (Refresh(canWait: true))
                return "The file was changed outside of the inspector and is shown again: repeat the edit.";

            var document = View.Document;
            var edit = change(document.File);
            var printed = new ScriptEditing(Language).Print(edit.File, m_Kind);
            if (!printed.IsValid)
                return $"The edit is not written, the script would be broken: {printed.Errors[0].Message}";

            if (printed.Text == Language.Printer.Print(document.File))
                return null;

            // До записи: выбор и свернутость читают все редакторы файла, в том числе созданный заново после переимпорта
            var selected = View.Selected;
            var changed = ScriptDocument.FromTree(Language, edit.File);
            View.State.SaveSelection(changed.FindBlock(edit));
            View.State.MoveFolds(document, changed);
            if (View.HasKeyboardFocus)
                View.State.RequestFocus();

            var error = m_History.Write(document.Text, printed.Text, undoName);
            if (error != null)
            {
                View.State.SaveSelection(selected);
                View.State.MoveFolds(changed, document);
            }

            // В окне записанный файл уже показан по событию Changed
            if (error != null || panel == null)
                HandleWritten();

            return error;
        }

        // Файл записан здесь, в другом инспекторе или через Undo
        private void HandleWritten()
        {
            m_WriteTime = default;
            Refresh(canWait: true);
        }

        // Можно ли править сейчас; почему нельзя или почему не записана последняя правка - под шапкой
        private void UpdateAccess()
        {
            var blocker = ScriptFileHistory.GetPlayModeBlocker();
            View.IsEditable = blocker == null && View.Document.Blocker == null;
            var message = blocker ?? m_EditError;
            m_Message.text = message;
            m_Message.messageType = blocker != null ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
            m_Message.EnableInClassList("growth-hidden", message == null);
        }

#endregion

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
