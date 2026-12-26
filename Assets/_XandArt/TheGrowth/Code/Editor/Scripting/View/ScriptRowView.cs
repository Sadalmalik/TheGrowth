using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    // Строка скрипта: место под хэндл и сегменты с переносом. Модель строки - Row, узел и параметр - у сегментов
    public sealed class ScriptRowView : VisualElement
    {
        internal const string HandleClass = "script-row__handle--drag";

        private const string UnderlinedClass = "script-segment--underlined";

        private readonly VisualElement m_HandleSpace = CreateHandleSpace();
        private readonly List<ScriptSegmentView> m_Segments = new List<ScriptSegmentView>();

        public ScriptRowView(ScriptRow row, TagCatalog tags)
        {
            Row = row;
            AddToClassList("script-row");
            EnableInClassList("script-row--error", row.HasError);
            EnableInClassList("script-row--broken", row.Block.IsBroken);
            Add(m_HandleSpace);

            // ID строки в тексте команды не рисуется
            var command = row.Block.Command;
            if (command?.LineId != null && row == row.Block.Rows[0])
                tooltip = $"Line id: {ScriptSyntax.LineIdPrefix}{command.LineId}";

            var content = new VisualElement();
            content.AddToClassList("script-row__content");
            foreach (var segment in row.Segments)
            {
                var view = new ScriptSegmentView(segment, tags) { tooltip = GetTooltip(segment) };
                m_Segments.Add(view);
                content.Add(view);
            }

            Add(content);
        }

        public ScriptRow Row { get; }

        public IReadOnlyList<ScriptSegmentView> Segments => m_Segments;

        // Подчеркнуть все, что меняет клик по place: слова узла, ссылку на переменную вместе с владельцем; null - снять
        public void Underline(ScriptPlace place)
        {
            foreach (var view in m_Segments)
            {
                var other = view.Segment.Place;
                bool isTarget = other != null && (other.Equals(place) || other.GetVariable().Equals(place));
                view.EnableInClassList(UnderlinedClass, isTarget);
            }
        }

        // ✕ справа: видна у блока под курсором и выбранного, место занято всегда - строка не переносится иначе
        public static VisualElement CreateRemoveButton(Action clicked)
        {
            var button = EditorControlTool.CreateIconButton("✕", "Delete", clicked);
            button.AddToClassList("script-row__remove");
            return button;
        }

        public void AddHandle()
        {
            AddHandle(m_HandleSpace);
        }

        // ≡ на месте под хэндл: виден у блока под курсором и выбранного, за него блок перетаскивают (ScriptBlockDragging)
        public static void AddHandle(VisualElement space)
        {
            space.AddToClassList(HandleClass);
            for (var i = 0; i < 3; i++)
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.AddToClassList("script-row__handle-line");
                space.Add(line);
            }
        }

        // Место под хэндл слева: 10 px, чтобы строка под курсором не сдвигалась
        public static VisualElement CreateHandleSpace()
        {
            var space = new VisualElement();
            space.AddToClassList("script-row__handle");
            return space;
        }

        private string GetTooltip(ScriptSegment segment)
        {
            switch (segment.Kind)
            {
                case ScriptSegmentKind.Unset:
                    var result = Row.Block.Section.Property != null ? "the property is not evaluated" : "the command is skipped";
                    return $"'{segment.Text}' is not set: {result}, an error goes to the log.";
                case ScriptSegmentKind.AnySlot:
                    return "The expression is not set: the card can be placed on any field slot that accepts it.";
                case ScriptSegmentKind.Link:
                    return "Ctrl+click: go to section";
                default:
                    return string.Empty;
            }
        }

        public static Label CreateErrorNote(IEnumerable<ScriptError> errors)
        {
            var lines = errors.Select(FormatError);
            var note = new Label(string.Join("\n", lines)) { enableRichText = false };
            note.AddToClassList("script-error-note");
            return note;
        }

        private static string FormatError(ScriptError error)
        {
            var column = error.Column > 0 ? $", column {error.Column}" : string.Empty;
            return $"line {error.Line}{column}: {error.Message}";
        }

        public static void SetSourceFont(Label label)
        {
            label.enableRichText = false;
            label.AddToClassList("script-source");
            if (EditorGUIUtility.Load("Fonts/RobotoMono/RobotoMono-Regular.ttf") is Font font)
                label.style.unityFontDefinition = FontDefinition.FromFont(font);
        }
    }

    // Сегмент строки: надпись цвета своего вида или чип тега
    public sealed class ScriptSegmentView : VisualElement
    {
        private const string EditedClass = "script-segment--edited";
        private const string SuffixName = "suffix";

        public ScriptSegmentView(ScriptSegment segment, TagCatalog tags)
        {
            Segment = segment;
            AddToClassList("script-segment");
            AddToClassList($"script-segment--{segment.Kind.ToString().ToLowerInvariant()}");
            EnableInClassList("script-segment--glued", segment.IsGlued);
            if (segment.Kind == ScriptSegmentKind.Tag)
            {
                Add(new TagChip(segment.Text, tags));
                return;
            }

            var label = new Label(segment.ToString()) { enableRichText = false };
            label.AddToClassList("script-segment__text");
            if (segment.Kind == ScriptSegmentKind.Broken)
                ScriptRowView.SetSourceFont(label);

            Add(label);
        }

        public ScriptSegment Segment { get; }

        // Поле ввода вместо текста, знаки после значения (m, %) остаются; EndEdit возвращает как было
        public void BeginEdit(ScriptLiteralField field)
        {
            AddToClassList(EditedClass);
            Insert(0, field);
            if (Segment.Suffix.Length > 0)
                Add(new Label(Segment.Suffix) { name = SuffixName });
        }

        public void EndEdit()
        {
            RemoveFromClassList(EditedClass);
            this.Q<ScriptLiteralField>()?.RemoveFromHierarchy();
            this.Q<Label>(SuffixName)?.RemoveFromHierarchy();
        }
    }
}
