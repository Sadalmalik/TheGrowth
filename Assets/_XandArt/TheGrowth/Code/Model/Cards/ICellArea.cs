using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Slots;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Узел набора клеток, который определяется только геометрией поля и клеткой карты: фигура или число переходов. Отдельно от
    /// вычисления узла в игре - для превью в редакторе скриптов.
    /// </summary>
    public interface ICellArea
    {
        // Карта, вокруг которой набор
        Evaluator<Entity> Center { get; }

        /// <param name="context">Для параметров узла; null - вне игры, параметр не литерал может бросить исключение.</param>
        /// <param name="field">null - экспедиции нет, набор пустой.</param>
        /// <param name="center">Слот карты; null или не клетка поля - набор пустой.</param>
        /// <param name="metrics">Размеры карты и клетки поля - для фигур.</param>
        SlotSet GetCells(ScriptContext context, FieldSlots field, Slot center, FieldMetrics metrics);
    }
}
