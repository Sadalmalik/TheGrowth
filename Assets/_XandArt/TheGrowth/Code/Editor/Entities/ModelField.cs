using System;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Ссылка на конфиг сущности заданных видов - поле объекта: перетаскивание из окна Project, клик подсвечивает ассет, двойной
    /// клик открывает. Конфиг другого вида не принимается. Кружок (и Enter, Space) открывает <see cref="ModelPicker"/> вместо
    /// окна выбора Unity: оно показывает конфиги всех видов. Записан конфиг другого вида - красная обводка.
    /// </summary>
    public sealed class ModelField : VisualElement
    {
        private readonly SerializedProperty m_Property;
        private readonly ModelKindAttribute m_Kinds;
        private readonly ObjectField m_Field;
        private readonly VisualElement m_Selector;

        // Подпись конфига в списке выбора; null - без подписей
        public Func<EntityModel, string> GetNote { get; set; }

        // Ссылка может быть пустой: в списке выбора есть None
        public bool CanClear { get; set; }

        /// <param name="label">Подпись слева; null - без подписи.</param>
        public ModelField(SerializedProperty property, ModelKindAttribute kinds, string label = null)
        {
            m_Property = property.Copy();
            m_Kinds = kinds;
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-model-field");

            m_Field = new ObjectField(label) { objectType = typeof(EntityModel), allowSceneObjects = false };
            m_Field.AddToClassList(ObjectField.alignedFieldUssClassName);
            m_Field.labelElement.tooltip = property.tooltip;
            m_Field.RegisterValueChangedCallback(HandleValue);
            m_Field.RegisterCallback<MouseDownEvent>(HandleMouseDown, TrickleDown.TrickleDown);
            m_Field.RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
            m_Field.RegisterCallback<DragUpdatedEvent>(HandleDrag, TrickleDown.TrickleDown);
            m_Field.RegisterCallback<DragPerformEvent>(HandleDrag, TrickleDown.TrickleDown);
            m_Selector = m_Field.Q(className: ObjectField.selectorUssClassName);
            m_Selector.RegisterCallback<ClickEvent>(_ => OpenPicker());
            Add(m_Field);

            Refresh();
            this.TrackPropertyValue(m_Property, _ => Refresh());
        }

        // Не тот вид - ссылка остается прежней
        public void SetModel(EntityModel model)
        {
            if (m_Kinds.Check(model) == null)
                EditorControlTool.Edit(m_Property, "Change Config", property => property.objectReferenceValue = model);

            Refresh();
        }

        public void Refresh()
        {
            bool isMixed = m_Property.hasMultipleDifferentValues;
            var model = isMixed ? null : m_Property.objectReferenceValue as EntityModel;
            m_Field.SetValueWithoutNotify(model);
            m_Field.showMixedValue = isMixed;
            EditorControlTool.SetError(this, m_Kinds.Check(model));
        }

        private void OpenPicker()
        {
            bool isMixed = m_Property.hasMultipleDifferentValues;
            var current = isMixed ? null : m_Property.objectReferenceValue as EntityModel;
            bool canClear = CanClear && (isMixed || current != null);
            var items = ModelPicker.CreateItems(m_Kinds, current, GetNote, canClear);
            ModelPicker.Open(m_Selector.parent, m_Kinds, items, SetModel);
        }

        private void HandleValue(ChangeEvent<UnityEngine.Object> evt)
        {
            evt.StopPropagation();
            SetModel(evt.newValue as EntityModel);
        }

        // Окно выбора Unity кружок открывает по нажатию мыши, список - по клику
        private void HandleMouseDown(MouseDownEvent evt)
        {
            if (evt.button == 0 && evt.target == m_Selector)
                evt.StopPropagation();
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode is not (KeyCode.Space or KeyCode.Return or KeyCode.KeypadEnter))
                return;

            evt.StopPropagation();
            OpenPicker();
        }

        // Тип объекта проверяет само поле, вид - нет
        private void HandleDrag(EventBase evt)
        {
            var dragged = DragAndDrop.objectReferences.OfType<EntityModel>().FirstOrDefault();
            if (m_Kinds.Check(dragged) == null)
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
            evt.StopPropagation();
        }
    }
}
