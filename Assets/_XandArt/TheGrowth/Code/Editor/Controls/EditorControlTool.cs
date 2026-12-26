using System;
using System.Collections.Generic;
using TheGrowth.EditorTools.Content;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Общее для контролов инспекторов на UI Toolkit: стили (<c>EditorControls.uss</c>), кнопки <c>+</c> и <c>✕</c>, отметка
    /// ошибки, правка сериализованного свойства одним шагом Undo.
    /// </summary>
    public static class EditorControlTool
    {
        public const string StylePath = ContentRegistryBuilder.ContentRoot + "/Code/Editor/Controls/EditorControls.uss";
        public const string ErrorClass = "growth-error";

        // Вместо значения, которое у выбранных объектов разное
        public const string MixedText = "—";

        public static void AddStyles(VisualElement element)
        {
            element.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
        }

        // Кнопка "+"; в clicked - сама кнопка: к ней привязывают всплывающий список
        public static Button CreateAddButton(string tooltip, Action<VisualElement> clicked)
        {
            var button = new Button { text = "+", tooltip = tooltip };
            button.AddToClassList("growth-add-button");
            button.clicked += () => clicked(button);
            return button;
        }

        // Плоская кнопка с символом: ✕, ↑, ↓
        public static Button CreateIconButton(string text, string tooltip, Action clicked)
        {
            var button = new Button(clicked) { text = text, tooltip = tooltip };
            button.AddToClassList("growth-icon-button");
            return button;
        }

        // Красная отметка с причиной в подсказке; null - ошибки нет. Подсказкой элемента управляет этот метод
        public static void SetError(VisualElement element, string message)
        {
            element.EnableInClassList(ErrorClass, message != null);
            element.tooltip = message ?? string.Empty;
        }

        // Вместо списка, если выбрано несколько объектов: размер списка записался бы во все
        public static Label CreateMultiEditNote()
        {
            var note = new Label("Multi-object editing is not supported");
            note.AddToClassList("growth-multi-edit-note");
            return note;
        }

        // Прокрутить к строке; у только что созданной размеров еще нет - после раскладки
        public static void ScrollTo(ScrollView scroll, VisualElement row)
        {
            if (row.layout.height > 0f)
                scroll.ScrollTo(row);
            else
                row.RegisterCallbackOnce<GeometryChangedEvent>(_ => scroll.ScrollTo(row));
        }

        public static List<string> GetStrings(SerializedProperty array)
        {
            var values = new List<string>(array.arraySize);
            for (var i = 0; i < array.arraySize; i++)
                values.Add(array.GetArrayElementAtIndex(i).stringValue);

            return values;
        }

        // Без применения: вызывается внутри Edit
        public static void AppendString(SerializedProperty array, string value)
        {
            array.arraySize++;
            array.GetArrayElementAtIndex(array.arraySize - 1).stringValue = value;
        }

        // Правка одним шагом Undo с именем undoName; ничего не изменилось - шага нет
        public static void Edit(SerializedProperty property, string undoName, Action<SerializedProperty> change)
        {
            var serialized = property.serializedObject;
            serialized.Update();
            change(property);
            if (serialized.ApplyModifiedProperties())
                Undo.SetCurrentGroupName(undoName);
        }
    }
}
