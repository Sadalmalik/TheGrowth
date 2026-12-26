using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Model.Cards;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.SceneObjects;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    // Бокс параметров модели: превью карты, ID, вид, ссылка на файл скрипта, теги, переменные
    internal sealed class EntityModelBox : VisualElement
    {
        private readonly EntityModel m_Model;
        private readonly Action<string, Action> m_Edit;
        private readonly EntityPreview m_Preview = new EntityPreview();
        private readonly EnumField m_Kind;
        private readonly VisualElement m_Script = new VisualElement();
        private readonly Label m_ScriptSummary = new Label();
        private readonly TagListField m_Tags;
        private readonly VariableListField m_Variables;
        private readonly List<EntityFieldView> m_Fields = new List<EntityFieldView>();

        // Показанные файл скрипта и причина, по которой его нельзя создать
        private string m_ScriptPath;
        private string m_ScriptBlocker;

        public EnumField KindField => m_Kind;
        public EntityPreview Preview => m_Preview;
        public IReadOnlyList<EntityFieldView> Fields => m_Fields;

        // Есть, только если файла скрипта нет; создать нельзя - недоступна, причина в подсказке
        public Button CreateScriptButton => m_Script.Q<Button>();

        // Подпись у ссылки на файл скрипта
        public string ScriptSummary => m_ScriptSummary.text;

        public event Action ScriptCreated;

        /// <param name="edit">Выполнить правку конфига одним шагом Undo с этим именем.</param>
        public EntityModelBox(
            EntityModel model,
            SerializedObject serialized,
            TagCatalog tags,
            VariableCatalog variables,
            Action<string, Action> edit)
        {
            m_Model = model;
            m_Edit = edit;
            AddToClassList("entity-model__box");
            Add(m_Preview);

            var fields = new VisualElement();
            fields.AddToClassList("entity-model__fields");
            Add(fields);

            var id = serialized.FindProperty(EntityModelFields.Id);
            var idField = new PropertyField(id, string.Empty);
            AddField(fields, id, CreateRow("Id", id.tooltip, idField));

            // Без привязки: смена вида и дописанные компоненты - один шаг Undo
            var kind = serialized.FindProperty(EntityModelFields.Kind);
            m_Kind = new EnumField(model.Kind);
            m_Kind.RegisterValueChangedCallback(evt => SetKind((EntityKind)evt.newValue));
            AddField(fields, kind, CreateRow("Kind", kind.tooltip, m_Kind));

            var script = serialized.FindProperty(EntityModelFields.Script);
            m_ScriptSummary.AddToClassList("entity-model__script-summary");
            const string scriptTooltip = "Hooks and properties of the entity: '<asset name>.script' next to the asset";
            AddField(fields, script, CreateRow("Script", scriptTooltip, m_Script));
            ShowScript();

            var tagList = serialized.FindProperty(EntityModelFields.Tags);
            m_Tags = new TagListField(tagList, tags);
            AddField(fields, tagList, CreateRow("Tags", tagList.tooltip, m_Tags), isErrorInContent: true);

            var variableList = serialized.FindProperty(EntityModelFields.Variables);
            m_Variables = new VariableListField(variableList, variables, VariableScope.Card, "Variables");
            AddField(fields, variableList, m_Variables, isErrorInContent: true);
        }

        private void SetKind(EntityKind kind)
        {
            m_Edit("Change Kind", () => EntityModelEditing.SetKind(m_Model, kind));
        }

        private void AddField(
            VisualElement parent,
            SerializedProperty property,
            VisualElement content,
            bool isErrorInContent = false)
        {
            var field = new EntityFieldView(property.propertyPath, content, isErrorInContent);
            m_Fields.Add(field);
            parent.Add(field);
        }

        private static VisualElement CreateRow(string label, string tooltip, VisualElement content)
        {
            var row = new VisualElement();
            row.AddToClassList("entity-model__row");

            var title = new Label(label) { tooltip = tooltip };
            title.AddToClassList("entity-model__label");
            row.Add(title);

            content.AddToClassList("entity-model__value");
            row.Add(content);
            return row;
        }

        // То, что не обновляется привязкой: вид, превью, файл скрипта (нет - null), реестры
        public void Refresh(string scriptPath, TagCatalog tags, VariableCatalog variables)
        {
            m_Kind.SetValueWithoutNotify(m_Model.Kind);
            m_Preview.Show(m_Model);
            m_Tags.SetCatalog(tags);
            m_Variables.SetCatalog(variables);
            RefreshScript(scriptPath);
        }

        // Без изменений строка остается прежней: новая кнопка под указателем потеряла бы начатый клик
        private void RefreshScript(string path)
        {
            var blocker = path == null ? EntityScriptTool.GetCreateBlocker(m_Model) : null;
            if (path == m_ScriptPath && blocker == m_ScriptBlocker)
                return;

            m_ScriptPath = path;
            m_ScriptBlocker = blocker;
            ShowScript();
        }

        private void ShowScript()
        {
            m_Script.Clear();
            if (m_ScriptPath != null)
            {
                var row = new VisualElement();
                row.AddToClassList("entity-model__script");
                row.Add(CreateScriptLink(m_ScriptPath));
                row.Add(m_ScriptSummary);
                m_Script.Add(row);
                return;
            }

            var button = new Button(CreateScript)
            {
                text = "Create",
                tooltip = m_ScriptBlocker ?? "Create an empty script file next to the asset",
            };
            button.SetEnabled(m_ScriptBlocker == null);
            m_Script.Add(button);
        }

        private static Label CreateScriptLink(string path)
        {
            var link = new Label(Path.GetFileName(path)) { tooltip = path };
            link.AddToClassList("entity-model__script-link");
            link.AddManipulator(new Clickable(() => PingAsset(path)));
            return link;
        }

        private static void PingAsset(string path)
        {
            EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
        }

        // Что есть в файле скрипта, который показан внизу инспектора
        public void ShowScriptSummary(ScriptDocument document)
        {
            m_ScriptSummary.text = $"{GetSummary(document)} — below";
        }

        private string GetSummary(ScriptDocument document)
        {
            if (document.Blocker != null)
                return "not parsed";

            var sections = document.Sections.Where(section => section.Section != null).ToList();
            bool isSceneObject = m_Model.Kind == EntityKind.SceneObject;
            var hookCount = CountKnown(isSceneObject ? SceneObjectHooks.All : CardHooks.All);
            var eventCount = isSceneObject ? CountKnown(GameEvents.All) : 0;
            var parts = new List<string>();
            AddCount(hookCount, "hook", "hooks");
            AddCount(eventCount, "event", "events");
            AddCount(sections.Count - hookCount - eventCount, "other section", "other sections");
            AddCount(document.Sections.Count - sections.Count, "property", "properties");
            return parts.Count > 0 ? string.Join(", ", parts) : "empty";

            int CountKnown(IReadOnlyList<ScriptSectionDeclaration> known)
            {
                return sections.Count(section => known.Any(item => item.Name == section.Name));
            }

            void AddCount(int count, string one, string many)
            {
                if (count > 0)
                    parts.Add($"{count} {(count == 1 ? one : many)}");
            }
        }

        private void CreateScript()
        {
            EntityScriptTool.Create(m_Model);
            ScriptCreated?.Invoke();
        }

        public List<ConfigProblem> ShowErrors(List<ConfigProblem> errors)
        {
            foreach (var field in m_Fields)
                errors = field.ShowErrors(errors);

            return errors;
        }
    }
}
