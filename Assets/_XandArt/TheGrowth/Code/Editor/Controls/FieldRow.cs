using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    // Подпись и содержимое, выровненные по колонке подписей инспектора (выравнивание дает только BaseField)
    internal sealed class FieldRow : BaseField<bool>
    {
        public FieldRow(string label, VisualElement content)
            : base(label, content)
        {
            AddToClassList(alignedFieldUssClassName);
            AddToClassList("growth-field-row");
            focusable = false;
        }
    }
}
