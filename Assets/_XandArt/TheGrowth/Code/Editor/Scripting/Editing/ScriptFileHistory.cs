using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Undo правок файла скрипта: Undo Unity файлов не знает, поэтому отменяет текст в этом объекте, а он записывает файл.
    /// Один на файл, живет до закрытия Unity: от инспектора и перезагрузки скриптов не зависит. Файл пишется, только если на
    /// диске то, что записала последняя правка: чужой текст не затирается, шаги до него сбрасываются.
    /// </summary>
    internal sealed class ScriptFileHistory : ScriptableObject
    {
        public const string PlayModeBlocker = "Editing is disabled in Play Mode: scripts are already loaded by the game.";

        // В SessionState нет отличия "не задано" от пустой строки; скриптом такой текст быть не может
        private const string NotWritten = "<not written>";

        [SerializeField]
        private string m_Path;

        [SerializeField]
        private string m_Text;

        // Текст последней записи - вне объекта: сам объект Undo возвращает назад вместе со всеми полями
        private string WrittenText
        {
            get => SessionState.GetString($"TheGrowth.ScriptHistory/{m_Path}", NotWritten);
            set => SessionState.SetString($"TheGrowth.ScriptHistory/{m_Path}", value);
        }

        // Файл записан правкой, Undo или Redo
        public event Action Changed;

        public static ScriptFileHistory Get(string path)
        {
            var history = Resources.FindObjectsOfTypeAll<ScriptFileHistory>().FirstOrDefault(item => item.m_Path == path);
            if (history != null)
                return history;

            history = CreateInstance<ScriptFileHistory>();
            history.hideFlags = HideFlags.HideAndDontSave;
            history.name = path;
            history.m_Path = path;
            return history;
        }

        // Почему сейчас нельзя менять ни один файл; null - можно
        public static string GetPlayModeBlocker()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ? PlayModeBlocker : null;
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += HandleUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndoRedo;
        }

        private void HandleUndoRedo()
        {
            var error = Apply(GetPlayModeBlocker());
            if (error != null)
                Debug.LogWarning($"[Scripts] Undo is not applied to '{m_Path}': {error}");
        }

        /// <summary>
        /// Записать текст, который вернул Undo или Redo. null - записано или этот файл шаг не менял; иначе причина, файл прежний.
        /// </summary>
        internal string Apply(string blocker)
        {
            var written = WrittenText;
            if (written == NotWritten || m_Text == written)
                return null;

            var text = m_Text;
            var current = ScriptFileTool.Read(m_Path, out string error, out _);
            if (current != null)
                error = blocker;

            if (error == null && current != written)
            {
                Undo.ClearUndo(this);
                error = "the file was changed outside of the inspector";
            }

            error ??= WriteFile(written, text);
            if (error != null)
            {
                // Отказанный шаг забыт: иначе его повторил бы следующий чужой Undo
                m_Text = written;
                return error;
            }

            Changed?.Invoke();
            return null;
        }

        /// <summary>Записать правку одним шагом Undo. null - записано, иначе причина: файл не изменен.</summary>
        /// <param name="expected">Текст файла, с которым работала правка.</param>
        public string Write(string expected, string text, string undoName)
        {
            var current = ScriptFileTool.Read(m_Path, out string error, out _);
            if (current == null)
                return error;

            if (current != expected)
                return ScriptFileTool.ChangedOutside;

            Sync(current);
            error = WriteFile(current, text);
            if (error != null)
                return error;

            m_Text = current;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(this, undoName);
            m_Text = text;
            Changed?.Invoke();
            return null;
        }

        // Переимпорт внутри записи создает инспектор заново, и тот вызывает Sync: последний текст к этому времени уже новый
        private string WriteFile(string expected, string text)
        {
            var previous = WrittenText;
            WrittenText = text;
            var error = ScriptFileTool.Write(m_Path, expected, text);
            if (error != null)
                WrittenText = previous;

            return error;
        }

        // Текст файла прочитан: если его записала не последняя правка, прежние шаги Undo вернули бы файл мимо чужих изменений
        public void Sync(string current)
        {
            var written = WrittenText;
            if (written != NotWritten && current != written)
                Undo.ClearUndo(this);
        }
    }
}
