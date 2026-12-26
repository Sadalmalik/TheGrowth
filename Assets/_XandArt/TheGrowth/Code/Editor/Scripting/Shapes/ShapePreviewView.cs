using System;
using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Shapes;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    // Развернутое превью: сетка, под ней - что нарисовано и шаг сетки
    public sealed class ShapePreviewView : VisualElement
    {
        public ShapePreviewView(ShapePreview preview)
        {
            ShapeGridView.AddStyles(this);
            AddToClassList("shape-preview");
            tooltip = "Geometry on an empty test grid, the card is in the middle. Conditions on cards are not shown. " +
                "Walls are not shown either: in the game, slots around goes around them.";
            Add(new ShapeGridView(preview));
            AddCaption(GetCaption(preview));
            AddCaption(FormattableString.Invariant($"{preview.Step.x:0.###} × {preview.Step.y:0.###} m"));
        }

        private void AddCaption(string text)
        {
            var caption = new Label(text);
            caption.AddToClassList("shape-preview__caption");
            Add(caption);
        }

        private static string GetCaption(ShapePreview preview)
        {
            if (preview.IsEmpty)
                return $"no cells within {ShapePreviewBuilder.MaxRadius}";

            var name = preview.Nodes.All(node => node is Evaluator<Shape>) ? "shape" : "slots";
            return preview.IsCropped ? $"{name}, cropped" : name;
        }
    }
}
