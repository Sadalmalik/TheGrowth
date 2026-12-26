using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.Shapes
{
    // Единица размеров фигуры
    public enum ShapeUnit
    {
        // Локальные единицы графа
        [ScriptToken("m", IsSuffix = true)]
        Meters,

        // Шаг сетки из настроек поля, вдоль осей графа: по X и по Z - свой
        [ScriptToken("cells")]
        Cells,
    }
}
