using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Scripting;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Инспектор <see cref="EntityModel"/>: шапка с ошибками, бокс параметров (<see cref="EntityModelBox"/>), компоненты
    /// разделами (<see cref="EntityComponentView"/>), <c>Add Component</c> - список с поиском, внизу - редактор скрипта
    /// (<see cref="ScriptFileView"/>). Ошибки (<see cref="EntityModelChecks.FindErrors"/>) - у своих полей. Компоненты правит
    /// <see cref="EntityModelEditing"/>, каждая правка - один шаг Undo; разделы создаются заново, когда меняется состав
    /// компонентов или вид.
    /// </summary>
    [CustomEditor(typeof(EntityModel))]
    public sealed class EntityModelEditor : UnityEditor.Editor
    {
        private const string StylePath = ContentRegistryBuilder.ContentRoot + "/Code/Editor/Entities/EntityModelEditor.uss";

        private readonly List<EntityComponentView> m_Components = new List<EntityComponentView>();
        private EntityModelHeader m_Header;
        private EntityModelBox m_Box;
        private VisualElement m_ComponentList;
        private VisualElement m_ScriptPlace;
        private ScriptFileView m_Script;

        // Состав компонентов, для которого созданы разделы; файл скрипта, который показан внизу
        private string m_Structure;
        private string m_ScriptPath;

        private EntityModel Model => (EntityModel)target;

        internal EntityModelHeader Header => m_Header;
        internal EntityModelBox Box => m_Box;
        internal IReadOnlyList<EntityComponentView> Components => m_Components;

        // null - файла скрипта нет
        internal ScriptFileView Script => m_Script;

        private void OnEnable()
        {
            Undo.undoRedoPerformed += RefreshShown;
            EditorApplication.projectChanged += RefreshShown;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RefreshShown;
            EditorApplication.projectChanged -= RefreshShown;
        }

        // Undo - сразу: привязка к удаленному компоненту до следующей проверки изменений читала бы чужие данные. Изменения
        // проекта - файл скрипта создан, удален или переименован: сам конфиг при этом может остаться прежним
        private void RefreshShown()
        {
            if (m_Box != null && target != null)
                Refresh();
        }

        public override VisualElement CreateInspectorGUI()
        {
            m_Header = new EntityModelHeader();
            m_Box = new EntityModelBox(
                Model,
                serializedObject,
                ContentCatalogTool.LoadTags(),
                ContentCatalogTool.LoadVariables(),
                Edit);
            m_Box.ScriptCreated += Refresh;
            m_ComponentList = new VisualElement();
            m_ScriptPlace = new VisualElement();
            m_Structure = null;
            m_ScriptPath = null;

            var root = new VisualElement();
            root.AddToClassList("entity-model");
            EditorControlTool.AddStyles(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            root.Add(m_Header);
            root.Add(m_Box);
            root.Add(m_ComponentList);
            root.Add(CreateAddButton());
            root.Add(m_ScriptPlace);
            Refresh();
            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            return root;
        }

        private Button CreateAddButton()
        {
            var button = new Button { text = "Add Component ▾" };
            button.AddToClassList("entity-model__add");
            button.clicked += () => ComponentPicker.Open(button, Model, AddComponent);
            return button;
        }

        internal void AddComponent(Type type)
        {
            Edit("Add Component", () => EntityModelEditing.Add(Model, type));
        }

        private void Edit(string undoName, Action change)
        {
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObject(Model, undoName);
            change();
            EditorUtility.SetDirty(Model);
            Refresh();
        }

        internal void Refresh()
        {
            serializedObject.Update();
            var scriptPath = EntityScriptTool.Find(Model);
            var tags = ContentCatalogTool.LoadTags();
            var variables = ContentCatalogTool.LoadVariables();
            m_Box.Refresh(scriptPath, tags, variables);
            RefreshComponents();
            RefreshScript(scriptPath);

            var scriptIds = ContentCatalogTool.LoadScriptIds();
            ShowErrors(EntityModelChecks.FindErrors(Model, tags, variables, scriptIds));
        }

        private void ShowErrors(List<ConfigProblem> errors)
        {
            var rest = m_Box.ShowErrors(errors);
            foreach (var component in m_Components)
                rest = component.ShowErrors(rest);

            m_Header.Show(errors.Count, rest);
        }

        private void RefreshComponents()
        {
            var structure = GetStructure(Model);
            if (structure == m_Structure)
                return;

            m_Structure = structure;
            m_ComponentList.Clear();
            m_Components.Clear();
            var list = serializedObject.FindProperty(EntityModelFields.Components);
            for (var i = 0; i < list.arraySize; i++)
            {
                var view = new EntityComponentView(Model, list.GetArrayElementAtIndex(i), i, Edit);
                m_Components.Add(view);
                m_ComponentList.Add(view);
            }

            m_ComponentList.Bind(serializedObject);
        }

        // Все, от чего зависят заголовки разделов и их кнопки
        private static string GetStructure(EntityModel model)
        {
            var missing = MissingComponentTool.Find(model).Select(index =>
                MissingComponentTool.TryGetType(model, index, out ManagedReferenceMissingType type)
                    ? $"{index}:{type.className}"
                    : $"{index}");
            var types = model.Components.Select(settings => settings?.GetType().FullName ?? "null");
            return $"{model.Kind}|{string.Join(",", types)}|{string.Join(",", missing)}";
        }

        private void RefreshScript(string path)
        {
            if (path != m_ScriptPath)
                ShowScript(path);

            // Зависит и от вида конфига
            if (m_Script != null)
                ShowScriptSummary();
        }

        private void ShowScript(string path)
        {
            m_ScriptPath = path;
            m_ScriptPlace.Clear();
            m_Script = path != null ? new ScriptFileView(path) : null;
            if (m_Script == null)
                return;

            m_ScriptPlace.Add(m_Script);
            m_Script.Refreshed += ShowScriptSummary;
        }

        private void ShowScriptSummary()
        {
            m_Box.ShowScriptSummary(m_Script.View.Document);
        }
    }
}
