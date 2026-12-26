using System.Globalization;
using System.Linq;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    // Файл исходным текстом, только для чтения: причина сверху, номера строк, ошибки под своими строками
    internal sealed class ScriptSourceView : VisualElement
    {
        public ScriptSourceView(ScriptDocument document)
        {
            var blocker = new HelpBox(document.Blocker, HelpBoxMessageType.Warning);
            blocker.AddToClassList("script-source-view__blocker");
            Add(blocker);

            var errors = document.Errors.ToLookup(error => error.Line);
            var lines = document.Text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var number = i + 1;
                var row = CreateRow(number, lines[i]);
                Add(row);
                if (!errors.Contains(number))
                    continue;

                row.AddToClassList("script-row--error");
                row.AddToClassList("script-row--broken");
                Add(ScriptRowView.CreateErrorNote(errors[number]));
                FirstError ??= row;
            }
        }

        // Строка с первой ошибкой; null - ошибок нет
        public VisualElement FirstError { get; }

        private static VisualElement CreateRow(int number, string text)
        {
            var row = new VisualElement();
            row.AddToClassList("script-row");
            var numberLabel = new Label(number.ToString(CultureInfo.InvariantCulture));
            ScriptRowView.SetSourceFont(numberLabel);
            numberLabel.AddToClassList("script-source-view__number");
            row.Add(numberLabel);

            var label = new Label(text);
            ScriptRowView.SetSourceFont(label);
            row.Add(label);
            return row;
        }
    }
}
