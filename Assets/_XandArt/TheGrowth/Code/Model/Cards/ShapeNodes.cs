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
    /// Узлы фигур (<see cref="Shape"/>): размеры, углы и масштаб - числа с дробной частью (<c>1.5</c>), литералом; единица
    /// размера - <see cref="ShapeUnit"/>: <c>2.5m</c>, <c>2 cells</c>. Неверное значение (отрицательный размер, масштаб не
    /// больше 0) - ошибка исполнения.
    /// </summary>
    internal static class ShapeNodeUtility
    {
        // Значение параметра; не задан (короткий шаблон) - fallback
        public static float Get(Evaluator<float> value, ScriptContext context, float fallback)
        {
            return value?.Evaluate(context) ?? fallback;
        }

        // Размер не меньше 0; иначе ошибка исполнения
        public static float GetSize(
            Evaluator<float> value,
            ShapeUnit unit,
            ScriptContext context,
            string node,
            string what)
        {
            var size = value.Evaluate(context);
            if (size < 0f)
                throw new InvalidOperationException(
                    $"{node}: the {what} is {PrimitiveShape.FormatSize(size, unit)}, it must be 0 or more");

            return size;
        }

        public static string Format(float value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    // Круг: circle 2m, circle 2 cells
    [Script("circle", "circle [Radius] [Unit]")]
    [ScriptInfo(ScriptCategory.Shapes, "Круг с центром в карте. Радиус — в метрах (m) или в клетках сетки (cells).")]
    public sealed class CircleNode : Evaluator<Shape>
    {
        public Evaluator<float> Radius;

        [ScriptDefault(ShapeUnit.Meters)]
        public ShapeUnit Unit;

        public override Shape Evaluate(ScriptContext context)
        {
            return new CircleShape(ShapeNodeUtility.GetSize(Radius, Unit, context, "circle", "radius"), Unit);
        }
    }

    /// <summary>
    /// Квадрат: размер - половина стороны, поворот в градусах (необязательно), затем масштаб по осям X и Z графа
    /// (необязательно). <c>square 2 cells</c> - 5 x 5 клеток.
    /// </summary>
    [Script("square", "square [Size] [Unit]")]
    [Script("square", "square [Size] [Unit] rotated [Angle]")]
    [Script("square", "square [Size] [Unit] scaled [ScaleX] [ScaleZ]")]
    [Script("square", "square [Size] [Unit] rotated [Angle] scaled [ScaleX] [ScaleZ]")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Квадрат с центром в карте. Размер — половина стороны, в m или cells. Сначала поворот в градусах, затем растяжение вдоль осей X и Z поля.")]
    public sealed class SquareNode : Evaluator<Shape>
    {
        public Evaluator<float> Size;

        [ScriptDefault(ShapeUnit.Meters)]
        public ShapeUnit Unit;

        [ScriptDefault(0f)]
        public Evaluator<float> Angle;

        [ScriptDefault(1f)]
        public Evaluator<float> ScaleX;

        [ScriptDefault(1f)]
        public Evaluator<float> ScaleZ;

        public override Shape Evaluate(ScriptContext context)
        {
            var size = ShapeNodeUtility.GetSize(Size, Unit, context, "square", "size");
            var angle = ShapeNodeUtility.Get(Angle, context, 0f);
            var scaleX = ShapeNodeUtility.Get(ScaleX, context, 1f);
            var scaleZ = ShapeNodeUtility.Get(ScaleZ, context, 1f);
            if (scaleX <= 0f || scaleZ <= 0f)
                throw new InvalidOperationException(
                    $"square: the scale is {ShapeNodeUtility.Format(scaleX)} {ShapeNodeUtility.Format(scaleZ)}, it must be above 0");

            return new SquareShape(size, angle, scaleX, scaleZ, Unit);
        }
    }

    // Ромб с диагоналями вдоль осей графа: rhombus 3 cells
    [Script("rhombus", "rhombus [Size] [Unit]")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Ромб с центром в карте, углы — на осях X и Z поля. Размер — от центра до угла, в m или cells.")]
    public sealed class RhombusNode : Evaluator<Shape>
    {
        public Evaluator<float> Size;

        [ScriptDefault(ShapeUnit.Meters)]
        public ShapeUnit Unit;

        public override Shape Evaluate(ScriptContext context)
        {
            return new RhombusShape(ShapeNodeUtility.GetSize(Size, Unit, context, "rhombus", "size"), Unit);
        }
    }

    // Линия из центра под углом (градусы) на длину в обе стороны: line 90 4m, line 0 1 cells
    [Script("line", "line [Angle] [Length] [Unit]")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Линия из карты в обе стороны. Длина — в m (шириной в карту) или cells: клеток вдоль линии. Угол в градусах: 0 — вдоль оси X поля, 90 — вдоль Z.")]
    public sealed class LineNode : Evaluator<Shape>
    {
        [ScriptDefault(0f)]
        public Evaluator<float> Angle;

        public Evaluator<float> Length;

        [ScriptDefault(ShapeUnit.Meters)]
        public ShapeUnit Unit;

        public override Shape Evaluate(ScriptContext context)
        {
            var angle = Angle.Evaluate(context);
            var length = ShapeNodeUtility.GetSize(Length, Unit, context, "line", "length");
            return new LineShape(angle, length, isTwoSided: true, Unit);
        }
    }

    // Луч из центра под углом (градусы) на длину в одну сторону: ray 0 3m, ray 90 2 cells
    [Script("ray", "ray [Angle] [Length] [Unit]")]
    [ScriptInfo(
        ScriptCategory.Shapes,
        "Луч от карты в одну сторону. Длина — в m (шириной в карту) или cells: клеток вдоль луча. Угол в градусах: 0 — +X поля, 90 — +Z, 180 — −X, 270 — −Z.")]
    public sealed class RayNode : Evaluator<Shape>
    {
        [ScriptDefault(0f)]
        public Evaluator<float> Angle;

        public Evaluator<float> Length;

        [ScriptDefault(ShapeUnit.Meters)]
        public ShapeUnit Unit;

        public override Shape Evaluate(ScriptContext context)
        {
            var angle = Angle.Evaluate(context);
            var length = ShapeNodeUtility.GetSize(Length, Unit, context, "ray", "length");
            return new LineShape(angle, length, isTwoSided: false, Unit);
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
    /// входит в фигуру-примитив. Размеры карты и клетки - из настроек поля (<see cref="FieldConfig"/>). Карта не на клетке
    /// поля - пусто.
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
            var metrics = FieldConfig.GetMetrics(context.Get<IContentRegistry>());
            return GetCells(context, system.Expedition?.Field, center, metrics);
        }

        Evaluator<Entity> ICellArea.Center => Card;

        public SlotSet GetCells(ScriptContext context, FieldSlots field, Slot center, FieldMetrics metrics)
        {
            // До проверки поля: неверное значение - ошибка исполнения и без экспедиции
            var shape = Shape.Evaluate(context);
            return field == null || center == null || shape == null
                ? SlotSet.Empty
                : new SlotSet(field.GetCellsIn(shape, center, metrics));
        }
    }

#endregion
}
