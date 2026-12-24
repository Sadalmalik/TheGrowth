using TheGrowth.EditorTools.Content;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Клетки превью: в фигуре и остальные, у клетки карты - рамка. Размер клеток подбирается так, чтобы сетка любого размера
    /// занимала одно и то же место: развернутая - справа от дерева, миниатюра - в заголовке свернутой секции. Клики пропускает.
    /// </summary>
    public sealed class ShapeGridView : VisualElement
    {
        private const string StylePath = ContentRegistryBuilder.ContentRoot + "/Code/Editor/Scripting/Shapes/ShapePreview.uss";

        // Ширина развернутой сетки и сторона миниатюры в пикселях
        private const int FullWidth = 112;
        private const int MiniatureSide = 20;

        public ShapeGridView(ShapePreview preview, bool isMiniature = false)
        {
            AddStyles(this);
            AddToClassList("shape-grid");
            EnableInClassList("shape-grid--miniature", isMiniature);
            pickingMode = PickingMode.Ignore;

            var size = preview.Size;
            var gap = isMiniature ? GetMiniatureGap(size) : GetGap(size);
            var cell = isMiniature ? GetMiniatureCell(size, gap) : GetCell(size, gap, preview.Step);
            style.width = (cell.x + gap) * size - gap;
            style.height = (cell.y + gap) * size - gap;

            for (var row = 0; row < size; row++)
            {
                for (var column = 0; column < size; column++)
                    Add(CreateCell(preview, column, row, cell, gap));
            }
        }

        internal static void AddStyles(VisualElement element)
        {
            element.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
        }

        private static VisualElement CreateCell(
            ShapePreview preview,
            int column,
            int row,
            Vector2Int size,
            int gap)
        {
            bool isCenter = column == preview.Center && row == preview.Center;
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("shape-grid__cell");
            element.EnableInClassList("shape-grid__cell--center", isCenter);
            element.EnableInClassList("shape-grid__cell--inside", preview.Contains(column, row));

            element.style.left = (size.x + gap) * column;
            element.style.top = (size.y + gap) * row;
            element.style.width = size.x;
            element.style.height = size.y;
            if (isCenter)
                AddFrame(element, Mathf.Min(size.x, size.y));

            return element;
        }

        // Рамка внутри клетки: 3 px при стороне 20 px, на мелких клетках - 1 px
        private static void AddFrame(VisualElement element, int side)
        {
            var width = Mathf.Max(1, Mathf.RoundToInt(side / 6f));
            if (width * 2 >= side)
            {
                // На заливку внутри рамки не остается места
                element.AddToClassList("shape-grid__cell--solid");
                return;
            }

            element.style.borderLeftWidth = width;
            element.style.borderTopWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderBottomWidth = width;
        }

        private static int GetGap(int size)
        {
            if (size <= 5)
                return 3;

            return size <= 9 ? 2 : 1;
        }

        // Пропорции клетки - как у шага сетки
        private static Vector2Int GetCell(int size, int gap, Vector2 step)
        {
            var width = (FullWidth - gap * (size - 1)) / size;
            return new Vector2Int(width, Mathf.RoundToInt(width * step.y / step.x));
        }

        private static int GetMiniatureGap(int size)
        {
            return size <= 7 ? 1 : 0;
        }

        private static Vector2Int GetMiniatureCell(int size, int gap)
        {
            var side = Mathf.Max(1, (MiniatureSide - gap * (size - 1)) / size);
            return new Vector2Int(side, side);
        }
    }
}
