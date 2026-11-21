using System;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// ID конфигов в скриптах: литерал-идентификатор в параметре типа конфига (наследник
    /// <c>UnityEngine.Object</c>). Реализация - реестр контента (позже); в тестах и импортёре - заглушки.
    /// </summary>
    public interface IScriptContentResolver
    {
        // Конфиг типа type по ID. false - такого ID нет (ошибка разбора)
        bool TryResolve(Type type, string id, out object value);

        // ID конфига для принтера. false - объект не из реестра
        bool TryGetId(object value, out string id);
    }
}
