using System;
using System.Collections.Generic;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Выпадающий список для поля <c>bool</c> или enum со своими подписями. Пункт, который сейчас не действует, выбрать
    /// нельзя; если он уже стоит в ассете - показан серым с пометкой <c>no effect</c>.
    /// </summary>
    internal sealed class ProfileChoiceField : BaseField<int>
    {
        private const string NoEffectClass = "animation-profile__choice--no-effect";

        private readonly SerializedProperty m_Property;
        private readonly IReadOnlyList<ProfileChoice> m_Options;
        private readonly Func<int, bool> m_HasEffect;
        private readonly VisualElement m_Input;
        private readonly TextElement m_Text;

        public string Text => m_Text.text;

        public ProfileChoiceField(
            SerializedProperty property,
            IReadOnlyList<ProfileChoice> options,
            Func<int, bool> hasEffect = null)
            : this(new VisualElement())
        {
            m_Property = property;
            m_Options = options;
            m_HasEffect = hasEffect;
            Refresh();
        }

        // Вид - как у стандартного выпадающего списка редактора
        private ProfileChoiceField(VisualElement input) : base(null, input)
        {
            m_Input = input;
            AddToClassList(BasePopupField<int, int>.ussClassName);
            input.AddToClassList(BasePopupField<int, int>.inputUssClassName);
            m_Text = new TextElement { pickingMode = PickingMode.Ignore };
            m_Text.AddToClassList(BasePopupField<int, int>.textUssClassName);
            input.Add(m_Text);
            var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList(BasePopupField<int, int>.arrowUssClassName);
            input.Add(arrow);

            input.RegisterCallback<PointerDownEvent>(HandlePointerDown);
            RegisterCallback<NavigationSubmitEvent>(HandleSubmit);
        }

        private void HandlePointerDown(PointerDownEvent evt)
        {
            if (evt.button != (int)MouseButton.LeftMouse)
                return;

            ShowMenu();
            evt.StopPropagation();
        }

        private void HandleSubmit(NavigationSubmitEvent evt)
        {
            ShowMenu();
            evt.StopPropagation();
        }

        private void ShowMenu()
        {
            var menu = new GenericMenu();
            foreach (var choice in m_Options)
            {
                int option = choice.Value;
                bool isCurrent = !showMixedValue && option == value;
                var content = new GUIContent(choice.Text);
                if (CanPick(option))
                    menu.AddItem(content, isCurrent, () => Pick(option));
                else
                    menu.AddDisabledItem(content, isCurrent);
            }

            menu.DropDown(m_Input.worldBound);
        }

        public bool CanPick(int option)
        {
            return m_HasEffect == null || m_HasEffect(option);
        }

        // Запись во все выделенные профили, один шаг Undo
        public void Pick(int option)
        {
            EditorControlTool.Edit(m_Property, "Change Animation Profile", property => WriteValue(property, option));
            Refresh();
        }

        public void Refresh()
        {
            SetValueWithoutNotify(ReadValue());
            showMixedValue = m_Property.hasMultipleDifferentValues;
            UpdateText();
        }

        protected override void UpdateMixedValueContent()
        {
            UpdateText();
        }

        private int ReadValue()
        {
            if (m_Property.propertyType == SerializedPropertyType.Boolean)
                return m_Property.boolValue ? 1 : 0;

            return m_Property.intValue;
        }

        private static void WriteValue(SerializedProperty property, int option)
        {
            if (property.propertyType == SerializedPropertyType.Boolean)
                property.boolValue = option != 0;
            else
                property.intValue = option;
        }

        private void UpdateText()
        {
            bool hasEffect = showMixedValue || CanPick(value);
            EnableInClassList(NoEffectClass, !hasEffect);
            if (showMixedValue)
            {
                m_Text.text = mixedValueString;
                return;
            }

            var text = GetText(value);
            m_Text.text = hasEffect ? text : $"{text} — no effect";
        }

        private string GetText(int option)
        {
            foreach (var choice in m_Options)
                if (choice.Value == option)
                    return choice.Text;

            return option.ToString();
        }
    }
}
