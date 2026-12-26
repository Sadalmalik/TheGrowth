using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Компонент конфига сущности - раздел: имя, ключ, <c>↑</c> <c>↓</c> <c>✕</c> и поля. Кнопка недоступна - причина в подсказке.
    /// Компонент пропавшего типа - раздел с именем типа, без полей и перестановки. Свёрнутость - одна на тип компонента.
    /// </summary>
    internal sealed class EntityComponentView : VisualElement
    {
        private const string StatePrefix = "TheGrowth.EntityModel.";

        private readonly EntityModel m_Model;
        private readonly int m_Index;
        private readonly string m_Path;
        private readonly Action<string, Action> m_Edit;
        private readonly SectionBox m_Box;
        private readonly EntityFieldView m_Error;
        private readonly List<EntityFieldView> m_Fields = new List<EntityFieldView>();

        public Button UpButton { get; private set; }

        public Button DownButton { get; private set; }

        public Button RemoveButton { get; private set; }

        public string Title => m_Box.Q<Label>(className: "growth-section__title").text;
        public string Note => m_Box.Note;
        public IReadOnlyList<EntityFieldView> Fields => m_Fields;

        // Ошибка компонента целиком; null - нет
        public string Error => m_Error.Error;

        /// <param name="component">Элемент списка компонентов с номером <paramref name="index"/>.</param>
        /// <param name="edit">Выполнить правку конфига одним шагом Undo с этим именем.</param>
        public EntityComponentView(EntityModel model, SerializedProperty component, int index, Action<string, Action> edit)
        {
            m_Model = model;
            m_Index = index;
            m_Path = component.propertyPath;
            m_Edit = edit;
            name = m_Path;
            AddToClassList("entity-model__component");

            var settings = model.Components[index];
            m_Box = settings != null ? CreateBox(settings) : CreateStub();
            Add(m_Box);
            m_Error = new EntityFieldView(m_Path);
            m_Box.Add(m_Error);
            if (settings != null)
                CreateFields(component);
        }

        private SectionBox CreateBox(ComponentSettings settings)
        {
            var type = settings.GetType();
            var key = settings.Key ?? "no key";
            var box = new SectionBox(EntityModelEditing.GetDisplayName(type), $"{StatePrefix}{type.FullName}")
            {
                Note = EntityModelEditing.IsRequired(m_Model, m_Index) ? $"{key} · required" : key,
            };
            AddMoveButtons(box);
            AddRemoveButton(box);
            return box;
        }

        // Пустой элемент списка или пропавший тип; пропавший тип переставить нельзя - потеряются его данные
        private SectionBox CreateStub()
        {
            bool isMissing = MissingComponentTool.Find(m_Model).Contains(m_Index);
            AddToClassList("entity-model__component--stub");
            var box = new SectionBox(isMissing ? "Missing type" : "Empty component");
            if (!isMissing)
                AddMoveButtons(box);
            else if (MissingComponentTool.TryGetType(m_Model, m_Index, out ManagedReferenceMissingType type))
                box.Note = MissingComponentTool.GetTypeName(type);

            AddRemoveButton(box);
            return box;
        }

        private void AddMoveButtons(SectionBox box)
        {
            UpButton = CreateMoveButton("↑", "Move up", m_Index - 1);
            DownButton = CreateMoveButton("↓", "Move down", m_Index + 1);
            box.Buttons.Add(UpButton);
            box.Buttons.Add(DownButton);
        }

        private Button CreateMoveButton(string text, string tooltip, int target)
        {
            bool canMove = EntityModelEditing.CanMove(m_Model, m_Index, target, out string reason);
            var button = EditorControlTool.CreateIconButton(
                text,
                reason ?? tooltip,
                () => m_Edit("Move Component", () => EntityModelEditing.Move(m_Model, m_Index, target)));
            button.SetEnabled(canMove);
            return button;
        }

        private void AddRemoveButton(SectionBox box)
        {
            bool canRemove = EntityModelEditing.CanRemove(m_Model, m_Index, out string reason);
            RemoveButton = EditorControlTool.CreateIconButton(
                "✕",
                reason ?? "Remove component",
                () => m_Edit("Remove Component", () => EntityModelEditing.Remove(m_Model, m_Index)));
            RemoveButton.SetEnabled(canRemove);
            box.Buttons.Add(RemoveButton);
        }

        private void CreateFields(SerializedProperty component)
        {
            var end = component.GetEndProperty();
            var child = component.Copy();
            bool hasChild = child.NextVisible(enterChildren: true);
            while (hasChild && !SerializedProperty.EqualContents(child, end))
            {
                var content = new PropertyField(child.Copy());
                var field = new EntityFieldView(child.propertyPath, content);
                m_Fields.Add(field);
                m_Box.Add(field);
                hasChild = child.NextVisible(enterChildren: false);
            }

            if (m_Fields.Count > 0)
                return;

            var note = new Label("No parameters");
            note.AddToClassList("entity-model__note");
            m_Box.Add(note);
        }

        // Показать ошибки компонента: у его полей, остальные - под заголовком; возвращает ошибки других полей конфига
        public List<ConfigProblem> ShowErrors(List<ConfigProblem> errors)
        {
            m_Box.EnableInClassList(EditorControlTool.ErrorClass, errors.Any(error => error.IsAt(m_Path)));
            foreach (var field in m_Fields)
                errors = field.ShowErrors(errors);

            return m_Error.ShowErrors(errors);
        }
    }
}
