using TheGrowth.Core.Tags;

namespace TheGrowth.EditorTools.Controls
{
    // Чип тега: цвет и описание (в подсказке) - из реестра; с ошибкой (error) - красный, причина в подсказке
    public sealed class TagChip : Chip
    {
        public TagChip(string tag, TagCatalog catalog)
            : this(tag, catalog, TagPicker.GetError(tag, catalog))
        {
        }

        public TagChip(string tag, TagCatalog catalog, string error)
            : base(string.IsNullOrEmpty(tag) ? "<empty>" : tag)
        {
            AddToClassList("growth-tag-chip");
            if (error != null)
            {
                EditorControlTool.SetError(this, error);
                return;
            }

            if (!catalog.TryGet(tag, out TagDeclaration declaration))
                return;

            tooltip = declaration.Description;
            if (declaration.Color is { } color)
                SetColor(color);
        }
    }
}
