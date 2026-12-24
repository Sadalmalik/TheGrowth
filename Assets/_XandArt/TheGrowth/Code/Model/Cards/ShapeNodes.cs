using System;
using System.Globalization;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Shapes;
using TheGrowth.Model.Slots;

namespace TheGrowth.Model.Cards
{
#region Shapes

    /// <summary>
    /// Узлы фигур (<see cref="Shape"/>): метры, углы и масштаб - числа с дробной частью (<c>1.5</c>), литералом. Неверное
    /// значение (отрицательный размер, масштаб не больше 0) - ошибка исполнения.
    /// </summary>
    internal static class ShapeNodeUtility
    {
        // Значение параметра; не задан (короткий шаблон) - fallback
        public static float Get(Evaluator<float> value, ScriptContext context, float fallback)
        {
            return value?.Evaluate(context) ?? fallback;
        }

        // Метры не меньше 0; иначе ошибка исполнения
        public static float Meters(float value, string node, string what)
        {
            if (value < 0f)
                throw new InvalidOperationException($"{node}: the {what} is {Format(value)}m, it must be 0 or more");

            return value;
        }

        public static string Format(float value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    // Круг радиусом в метрах: circle 2m
    [Script("circle", "circle [Radius]m")]
    [ScriptInfo(ScriptCategory.Shapes, "Круг с центром в карте. Радиус — в метрах.")]
    public sealed class CircleNode : Evaluator<Shape>
    {
        public Evaluator<float> Radius;

        public override Shape Evaluate(ScriptContext context)
        {
            return new CircleShape(ShapeNodeUtility.Meters(Radius.Evaluate(context), "circle", "radius"));
        }
    }

    /// <summary>
    /// Квадрат: размер - половина стороны в метрах, поворот в градусах (необязательно), затем масштаб по осям X и Z графа
    /// (необязательно). Ромб на сетке с неквадратным шагом - <c>square 1.06m rotated 45 scaled 1.5 2</c>.
    /// </summary>
    [Script("square", "square [Size]m")]
    [Script("square", "square [Size]m rotated [Angle]")]
    [Script("square", "square [Size]m scaled [ScaleX] [ScaleZ]")]
    [Script("square", "square [Size]m rotated [Angle] scaled [ScaleX] [ScaleZ]")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Квадрат с центром в карте. Размер — половина стороны в метрах. Сначала поворот в градусах, затем растяжение вдоль осей X и Z поля.")]
    public sealed class SquareNode : Evaluator<Shape>
    {
        public Evaluator<float> Size;

        [ScriptDefault(0f)]
        public Evaluator<float> Angle;

        [ScriptDefault(1f)]
        public Evaluator<float> ScaleX;

        [ScriptDefault(1f)]
        public Evaluator<float> ScaleZ;

        public override Shape Evaluate(ScriptContext context)
        {
            var size = ShapeNodeUtility.Meters(Size.Evaluate(context), "square", "size");
            var angle = ShapeNodeUtility.Get(Angle, context, 0f);
            var scaleX = ShapeNodeUtility.Get(ScaleX, context, 1f);
            var scaleZ = ShapeNodeUtility.Get(ScaleZ, context, 1f);
            if (scaleX <= 0f || scaleZ <= 0f)
                throw new InvalidOperationException(
                    $"square: the scale is {ShapeNodeUtility.Format(scaleX)} {ShapeNodeUtility.Format(scaleZ)}, it must be above 0");

            return new SquareShape(size, angle, scaleX, scaleZ);
        }
    }

    // Линия из центра под углом (градусы) на длину в метрах в обе стороны: line 90 4m
    [Script("line", "line [Angle] [Length]m")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Линия шириной в карту: длина в метрах откладывается от карты в обе стороны. Угол в градусах: 0 — вдоль оси X поля, 90 — вдоль Z.")]
    public sealed class LineNode : Evaluator<Shape>
    {
        [ScriptDefault(0f)]
        public Evaluator<float> Angle;

        public Evaluator<float> Length;

        public override Shape Evaluate(ScriptContext context)
        {
            var angle = Angle.Evaluate(context);
            return new LineShape(angle, ShapeNodeUtility.Meters(Length.Evaluate(context), "line", "length"), true);
        }
    }

    // Луч из центра под углом (градусы) на длину в метрах - в одну сторону: ray 0 3m
    [Script("ray", "ray [Angle] [Length]m")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Луч шириной в карту: длина в метрах, в одну сторону от карты. Угол в градусах: 0 — в сторону +X поля, 90 — +Z, 180 — −X, 270 — −Z.")]
    public sealed class RayNode : Evaluator<Shape>
    {
        [ScriptDefault(0f)]
        public Evaluator<float> Angle;

        public Evaluator<float> Length;

        public override Shape Evaluate(ScriptContext context)
        {
            var angle = Angle.Evaluate(context);
            return new LineShape(angle, ShapeNodeUtility.Meters(Length.Evaluate(context), "ray", "length"), false);
        }
    }

    // Точки A или B. Скелет совпадает с or наборов и условий - результат другого типа
    [Script("shapes_or", "[A] or [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Обе фигуры вместе: всё, что входит хотя бы в одну.")]
    public sealed class ShapesOr : Evaluator<Shape>
    {
        public Evaluator<Shape> A;
        public Evaluator<Shape> B;

        public override Shape Evaluate(ScriptContext context)
        {
            return Shape.Union(A.Evaluate(context), B.Evaluate(context));
        }
    }

    // Точки, которые есть и в A, и в B
    [Script("shapes_and", "[A] and [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Общая часть фигур: то, что входит в обе.")]
    public sealed class ShapesAnd : Evaluator<Shape>
    {
        public Evaluator<Shape> A;
        public Evaluator<Shape> B;

        public override Shape Evaluate(ScriptContext context)
        {
            return Shape.Intersection(A.Evaluate(context), B.Evaluate(context));
        }
    }

    // Точки A, которых нет в B (может убрать и центр)
    [Script("shapes_except", "[A] except [B]")]
    [ScriptInfo(ScriptCategory.Combine, "Первая фигура без той части, которую закрывает вторая.")]
    public sealed class ShapesExcept : Evaluator<Shape>
    {
        public Evaluator<Shape> A;
        public Evaluator<Shape> B;

        public override Shape Evaluate(ScriptContext context)
        {
            return Shape.Difference(A.Evaluate(context), B.Evaluate(context));
        }
    }

#endregion


#region Slot sets

    /// <summary>
    /// Клетки поля, центры которых в фигуре с центром в клетке карты (плоскость XZ графа), по порядку графа; клетка карты
    /// входит в фигуру-примитив. Ширина линий - ширина карты (<see cref="FieldConfig.CardSize"/>). Карта не на клетке поля -
    /// пусто.
    /// </summary>
    [Script("slots_in_shape", "slots in [Shape] around [Card]")]
    [ScriptInfo(
        ScriptCategory.NearCard,
        "Клетки поля, центр которых попадает в фигуру вокруг карты, вместе с её собственной; стены не мешают. Если карта не на поле — пусто.")]
    public sealed class SlotsInShapeEvaluator : Evaluator<SlotSet>, ICellArea
    {
        public Evaluator<Shape> Shape;
        public Evaluator<Entity> Card;

        public override SlotSet Evaluate(ScriptContext context)
        {
            var system = context.Get<SlotSystem>();
            var center = system.GetSlot(Card.Evaluate(context));
            var halfWidth = FieldConfig.GetCardSize(context.Get<IContentRegistry>()).x * 0.5f;
            return GetCells(context, system.Expedition?.Field, center, halfWidth);
        }

        Evaluator<Entity> ICellArea.Center => Card;

        public SlotSet GetCells(ScriptContext context, FieldSlots field, Slot center, float lineHalfWidth)
        {
            // До проверки поля: неверное значение - ошибка исполнения и без экспедиции
            var shape = Shape.Evaluate(context);
            return field == null || center == null || shape == null
                ? SlotSet.Empty
                : new SlotSet(field.GetCellsIn(shape, center, lineHalfWidth));
        }
    }

#endregion
}
