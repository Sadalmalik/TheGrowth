using System.IO;
using System.Text;
using TheGrowth.Core.Scripting;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Инспектор скрипта (<c>.script</c>, <c>.dialog</c>; E04, первый шаг): текст файла в поле правки, ошибки разбора с номерами
    /// строк, "Apply" пишет каноническую печать (<see cref="ScriptEditing"/>) - текст файла после правки равен тексту, который
    /// рисует принтер. Файл не в каноническом виде - пометка и "Normalize". Запись запрещена (<see cref="CanApply"/>), пока есть
    /// ошибки структуры файла (неразобранные строки пишутся исходным текстом); в Play (разобранные файлы закешированы на
    /// сессию), при реестре команд с ошибками и при заглушках вместо реестра контента поле только для чтения.
    /// Применить / отменить и вопрос о неприменённой правке при уходе с файла - механизм <see cref="AssetImporterEditor"/>.
    /// Undo нет: правка пишет файл на диск (дальше - VCS).
    /// </summary>
    [CustomEditor(typeof(ScriptFileImporter))]
    public sealed class ScriptFileImporterEditor : ScriptedImporterEditor
    {
        private static GUIStyle m_TextStyle;

        private ScriptEditing m_Editing;
        private string m_EditingError;
        private string m_FileText;
        private string m_Text;
        private ScriptCanonicalText m_Result;
        private ScriptFileKind m_Kind;
        private Vector2 m_Scroll;

        public override bool showImportedObject => false;

        protected override bool needsApplyRevert => true;

        private string AssetPath => ((AssetImporter)target).assetPath;

        private bool IsAsset => !string.IsNullOrEmpty(AssetPath) && File.Exists(AssetPath);

        // Моноширинный стиль; шрифт ОС не сохраняется в сцене и пересоздается, если редактор его выгрузил
        private static GUIStyle TextStyle
        {
            get
            {
                if (m_TextStyle != null && m_TextStyle.font != null)
                    return m_TextStyle;

                var font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Menlo", "Courier New" }, 12);
                font.hideFlags = HideFlags.HideAndDontSave;
                m_TextStyle = new GUIStyle(EditorStyles.textArea) { wordWrap = false, richText = false, font = font };
                return m_TextStyle;
            }
        }

        public override void OnEnable()
        {
            base.OnEnable();
            ScriptSyntax.TryGetFileKind(Path.GetExtension(AssetPath), out m_Kind);
            Reload();
        }

        public override void OnInspectorGUI()
        {
            if (!IsAsset)
            {
                ApplyRevertGUI();
                return;
            }

            var blocker = GetReadOnlyReason();
            if (blocker != null)
                EditorGUILayout.HelpBox(blocker, MessageType.Warning);

            if (blocker == null && m_Result is { IsValid: true } && m_Result.Text != m_Text)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(
                        "The text is not in the canonical form the inspector writes.",
                        MessageType.Info);
                    if (GUILayout.Button("Normalize", GUILayout.Width(80f), GUILayout.ExpandHeight(true)))
                        ReplaceText(m_Result.Text);
                }
            }

            DrawText(blocker != null);
            DrawErrors();
            ApplyRevertGUI();
        }

        private void DrawText(bool isReadOnly)
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll, GUILayout.MinHeight(200f), GUILayout.MaxHeight(600f));
            using (new EditorGUI.DisabledScope(isReadOnly))
            {
                EditorGUI.BeginChangeCheck();
                var text = EditorGUILayout.TextArea(m_Text, TextStyle, GUILayout.ExpandHeight(true));
                if (EditorGUI.EndChangeCheck())
                    SetText(text.Replace("\r\n", "\n"));
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawErrors()
        {
            if (m_Result is not { Errors: { Count: > 0 } })
                return;

            var builder = new StringBuilder();
            foreach (var error in m_Result.Errors)
                builder.AppendLine(
                    error.Column > 0
                        ? $"line {error.Line}, column {error.Column}: {error.Message}"
                        : $"line {error.Line}: {error.Message}");

            EditorGUILayout.HelpBox(builder.ToString().TrimEnd(), MessageType.Error);
        }

        public override bool HasModified()
        {
            return IsAsset && m_Text != m_FileText;
        }

        public override void DiscardChanges()
        {
            Reload();
            base.DiscardChanges();
        }

        protected override bool CanApply()
        {
            return GetReadOnlyReason() == null && m_Result is { IsValid: true };
        }

        /// <summary>
        /// Каноническая печать - в файл (UTF-8 без BOM, LF); переимпорт делает <see cref="AssetImporterEditor"/>. Язык
        /// пересобирается перед записью (могли добавиться переменные и теги); файл изменили снаружи после загрузки - запись
        /// отменяется, текст перечитывается.
        /// </summary>
        protected override void Apply()
        {
            if (!IsAsset)
                return;

            if (File.ReadAllText(AssetPath, Encoding.UTF8) != m_FileText)
            {
                Debug.LogWarning($"[Scripts] {AssetPath} changed outside the inspector: the edit is not applied, the file is reloaded");
                Reload();
                return;
            }

            m_Editing = ScriptEditing.ForProject(out m_EditingError);
            SetText(m_Text);
            if (!CanApply())
            {
                var reason = GetReadOnlyReason() ?? "the file structure has errors";
                Debug.LogWarning($"[Scripts] {AssetPath} is not applied: {reason}");
                return;
            }

            File.WriteAllText(AssetPath, m_Result.Text, new UTF8Encoding(false));
            m_FileText = m_Result.Text;
            ReplaceText(m_Result.Text);
            base.Apply();
        }

        // Почему поле только для чтения; null - правка разрешена (ошибки разбора правку не запрещают)
        private string GetReadOnlyReason()
        {
            if (m_Editing == null)
                return $"The script registry is invalid, the script is read-only:\n{m_EditingError}";

            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "Scripts are not edited in Play mode: parsed files are cached for the session.";

            return m_Editing.WriteBlocker != null ? $"The script is read-only: {m_Editing.WriteBlocker}" : null;
        }

        private void Reload()
        {
            m_Editing = ScriptEditing.ForProject(out m_EditingError);
            m_FileText = IsAsset ? File.ReadAllText(AssetPath, Encoding.UTF8) : string.Empty;
            ReplaceText(m_FileText);
        }

        // Текст из кода (Normalize, Apply, Reload): поле с фокусом держит свою копию текста - фокус снимается
        private void ReplaceText(string text)
        {
            GUIUtility.keyboardControl = 0;
            SetText(text);
        }

        private void SetText(string text)
        {
            m_Text = text;
            m_Result = IsAsset ? m_Editing?.Process(ScriptParser.GetFileId(AssetPath), m_Kind, text) : null;
        }
    }
}
