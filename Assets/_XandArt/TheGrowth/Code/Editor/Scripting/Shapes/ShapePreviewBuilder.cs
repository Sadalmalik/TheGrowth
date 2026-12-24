using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Graphs;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Shapes;
using TheGrowth.Model.Slots;
using UnityEngine;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Превью фигуры выражения. Клетки считают узлы игры (<see cref="ICellArea"/>, <see cref="SlotSetOperation"/>) на пустом поле
    /// со связями по сторонам клеток. Рисуется только геометрия: операнды без фигур - условия по картам - пропускаются, кроме
    /// <c>slot of</c> карты, вокруг которой фигура: это клетка карты.
    /// </summary>
    public sealed class ShapePreviewBuilder
    {
        // Клеток от карты до края самой маленькой и самой большой сетки
        public const int MinRadius = 2;
        public const int MaxRadius = 10;

        // На клетку больше самой большой сетки: видно, что фигура в нее не поместилась
        private const int FieldRadius = MaxRadius + 1;
        private const int FieldSide = FieldRadius * 2 + 1;

        private static ShapePreviewBuilder m_Shared;

        private readonly ScriptRegistry m_Registry;
        private readonly FieldMetrics m_Metrics;
        private FieldSlots m_Field;

        // Клетки по строкам снизу вверх (от -Z), в строке слева направо
        private FieldSlots Field => m_Field ??= CreateField();

        // Средняя клетка поля: в ней карта, вокруг которой фигура
        private Slot CardCell => Field.Cells[Field.Cells.Count / 2];

        // Шаг сетки превью - размер клетки из metrics: x - между столбцами, y - между строками
        public ShapePreviewBuilder(ScriptRegistry registry, FieldMetrics metrics)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            m_Metrics = metrics;
        }

        // Построитель редактора - один, пока реестр и настройки поля проекта те же: поле создается 5-20 мс
        public static ShapePreviewBuilder GetShared(ScriptRegistry registry)
        {
            var metrics = GraphFieldSettings.Metrics;
            if (m_Shared == null || m_Shared.m_Registry != registry || !m_Shared.m_Metrics.Equals(metrics))
                m_Shared = new ShapePreviewBuilder(registry, metrics);

            return m_Shared;
        }

        // null - фигуры нет или ее не показать: разные карты, незнакомый узел, вычитание с условием, параметр не вычислить
        public ShapePreview Build(object expression)
        {
            var center = FindCenter(expression);
            return TryGetFigure(expression, center, out Figure figure) && figure != null ? CreatePreview(figure) : null;
        }

#region Expression

        // Карта, вокруг которой первая фигура выражения; null - фигур нет
        private Evaluator<Entity> FindCenter(object value)
        {
            var node = ScriptPlace.Unwrap(value);
            return node is ICellArea area
                ? area.Center
                : GetValues(node).Select(FindCenter).FirstOrDefault(center => center != null);
        }

        /// <summary>
        /// false - фигура есть, но показать ее нельзя; <paramref name="figure"/> = null - в узле только условия по картам.
        /// </summary>
        /// <param name="center">Карта фигуры всего выражения (<see cref="FindCenter"/>).</param>
        private bool TryGetFigure(object value, Evaluator<Entity> center, out Figure figure)
        {
            figure = null;
            var node = ScriptPlace.Unwrap(value);
            switch (node)
            {
                // Операнд не задан
                case null:
                    return false;
                case ICellArea area:
                    figure = CreateFigure(area);
                    return figure != null;
                case SlotsExcept except:
                    return TrySubtract(except, center, out figure);
                case SlotsOr or SlotsAnd:
                    return TryCombine((SlotSetOperation)node, center, out figure);
                case SlotOfEvaluator { Card: { } card } when center != null && IsSameCard(card, center):
                    figure = new Figure(SlotSet.Of(CardCell), center, Array.Empty<ScriptNode>());
                    return true;
                case SlotsOfEvaluator slotsOf when ScriptPlace.Unwrap(slotsOf.Cards) is CardsInEvaluator cardsIn:
                    if (!TryGetFigure(cardsIn.Slots, center, out figure))
                        return false;

                    // Только клетки, где есть карты
                    MarkInexact(figure);
                    return true;
                default:
                    return !ContainsArea(node);
            }
        }

        private static void MarkInexact(Figure figure)
        {
            if (figure != null)
                figure.IsExact = false;
        }

        private bool TryCombine(SlotSetOperation operation, Evaluator<Entity> center, out Figure figure)
        {
            figure = null;
            if (!TryGetFigure(operation.A, center, out Figure a) || !TryGetFigure(operation.B, center, out Figure b))
                return false;

            if (a == null || b == null)
            {
                figure = a ?? b;
                MarkInexact(figure);
                return true;
            }

            figure = Combine(operation, a, b);
            return figure != null;
        }

        private bool TrySubtract(SlotsExcept except, Evaluator<Entity> center, out Figure figure)
        {
            if (!TryGetFigure(except.A, center, out figure))
                return false;

            // A except [B or C] - то же, что [A except B] except C: условие среди операндов фигуре не мешает
            var operands = new List<object>();
            CollectOrOperands(except.B, operands);
            foreach (var operand in operands)
            {
                if (!TryGetFigure(operand, center, out Figure removed))
                    return false;

                if (removed == null)
                {
                    MarkInexact(figure);
                    continue;
                }

                // Убирается из условия или только при условии: какие клетки останутся, решает игра
                if (figure == null || !removed.IsExact)
                    return false;

                figure = Combine(except, figure, removed);
                if (figure == null)
                    return false;
            }

            return true;
        }

        private static void CollectOrOperands(object value, List<object> operands)
        {
            if (ScriptPlace.Unwrap(value) is not SlotsOr union)
            {
                operands.Add(value);
                return;
            }

            CollectOrOperands(union.A, operands);
            CollectOrOperands(union.B, operands);
        }

        // null - фигуры вокруг разных карт
        private Figure Combine(SlotSetOperation operation, Figure a, Figure b)
        {
            if (!IsSameCard(a.Center, b.Center))
                return null;

            return new Figure(operation.Combine(a.Cells, b.Cells), a.Center, a.Nodes.Concat(b.Nodes).ToArray())
            {
                IsExact = a.IsExact && b.IsExact,
            };
        }

        // Как карты разных узлов лежат друг относительно друга, без игры не узнать; hero и hero - одна карта
        private bool IsSameCard(Evaluator<Entity> a, Evaluator<Entity> b)
        {
            return a.GetType() == b.GetType() && !GetParams(a).Any();
        }

        private bool ContainsArea(object value)
        {
            var node = ScriptPlace.Unwrap(value);
            return node is ICellArea || GetValues(node).Any(ContainsArea);
        }

        private bool HasUnset(object value)
        {
            var node = ScriptPlace.Unwrap(value);
            return node is ScriptNode scriptNode && GetParams(node).Any(scriptNode.IsUnset)
                || GetValues(node).Any(HasUnset);
        }

        private IEnumerable<object> GetValues(object node)
        {
            return GetParams(node).Select(param => param.Field.GetValue(node));
        }

        // Параметры всех шаблонов узла, поле - один раз; не узел с шаблоном - пусто
        private IEnumerable<ScriptParam> GetParams(object node)
        {
            if (node == null || !m_Registry.TryGetTemplates(node.GetType(), out IReadOnlyList<ScriptTemplate> templates))
                return Enumerable.Empty<ScriptParam>();

            return templates
                .SelectMany(template => template.Params)
                .GroupBy(param => param.Name)
                .Select(group => group.First());
        }

#endregion


#region Cells

        // null - без игры не вычислить
        private Figure CreateFigure(ICellArea area)
        {
            if (HasUnset(area))
                return null;

            SlotSet cells;
            try
            {
                cells = area.GetCells(null, Field, CardCell, m_Metrics);
            }
            catch (Exception)
            {
                // Параметру нужна игра (переменная, случайное число) или значение неверное: ошибку покажет игра
                return null;
            }

            var shape = GetValues(area).OfType<Evaluator<Shape>>().FirstOrDefault();
            return new Figure(cells, area.Center, new[] { shape ?? (ScriptNode)area });
        }

        private ShapePreview CreatePreview(Figure figure)
        {
            var points = new List<Vector2Int>();
            for (var i = 0; i < Field.Cells.Count; i++)
            {
                if (figure.Cells.Contains(Field.Cells[i]))
                    points.Add(new Vector2Int(i % FieldSide - FieldRadius, i / FieldSide - FieldRadius));
            }

            var extents = points.Select(GetExtent).ToArray();
            bool isEmpty = !extents.Any(extent => extent <= MaxRadius);
            var radius = isEmpty ? MinRadius : Mathf.Clamp(extents.Max(), MinRadius, MaxRadius);
            var size = radius * 2 + 1;
            var grid = new bool[size, size];
            foreach (var point in points.Where(point => GetExtent(point) <= radius))
                grid[radius + point.x, radius - point.y] = true;

            return new ShapePreview(figure.Nodes, m_Metrics.CellSize, grid, isEmpty, extents.Contains(FieldRadius));
        }

        // Клеток от карты до стороны квадрата, на которой лежит клетка
        private static int GetExtent(Vector2Int point)
        {
            return Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.y));
        }

        private FieldSlots CreateField()
        {
            var step = m_Metrics.CellSize;
            var corner = new Vector3(step.x, 0f, step.y) * FieldRadius;
            var grid = GridGenerator.Generate(
                GridType.Square,
                1f,
                step,
                HexOrientation.VertexUp,
                diagonals: false,
                -corner,
                corner);

            // Слотам поля сам конфиг графа не нужен
            var graph = ScriptableObject.CreateInstance<GraphModel>();
            for (var i = 0; i < grid.Cells.Count; i++)
                graph.SlotList.Add(new GraphSlot($"cell{i}", grid.Cells[i]));

            foreach (var (a, b) in grid.Neighbors)
                graph.LinkList.Add(new GraphLink($"link{a}_{b}", $"cell{a}", $"cell{b}"));

            var field = new FieldSlots(graph, SlotSystem.CellRules, SlotSystem.LinkRules);
            UnityEngine.Object.DestroyImmediate(graph);
            return field;
        }

#endregion

        // Геометрия части выражения
        private sealed class Figure
        {
            public Figure(SlotSet cells, Evaluator<Entity> center, IReadOnlyList<ScriptNode> nodes)
            {
                Cells = cells;
                Center = center;
                Nodes = nodes;
            }

            public SlotSet Cells { get; }

            public Evaluator<Entity> Center { get; }

            public IReadOnlyList<ScriptNode> Nodes { get; }

            // Клетки те же, что в игре: условий рядом с фигурой нет
            public bool IsExact { get; set; } = true;
        }
    }
}
