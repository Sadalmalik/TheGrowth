using System;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.Locations
{
    // Параметр команды - локация экспедиции: хаб - ошибка разбора, в списке редактора скриптов его нет
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ExpeditionLocationAttribute : Attribute, IScriptValueFilter
    {
        string IScriptValueFilter.Check(object value)
        {
            return value is LocationModel location && location.Type != LocationType.Expedition
                ? $"'{location.Id}' is not an expedition"
                : null;
        }
    }
}
