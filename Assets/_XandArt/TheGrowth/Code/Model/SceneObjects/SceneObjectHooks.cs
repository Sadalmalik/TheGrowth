using System.Collections.Generic;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.SceneObjects
{
    /// <summary>
    /// Хуки объекта сцены - секции файла его скрипта, с <c>[active object]</c>. Секции нет - хук ничего не делает. Вызывает
    /// <see cref="SceneObjectSystem.InvokeHook"/>. Игровые события объект получает отдельно (<c>GameEvents</c>).
    /// </summary>
    public static class SceneObjectHooks
    {
        // Игрок кликнул по вьюхе объекта
        public const string OnClicked = "OnClicked";

        public static readonly IReadOnlyList<ScriptSectionDeclaration> All = new[]
        {
            new ScriptSectionDeclaration(
                OnClicked,
                "Игрок кликнул по объекту: мышью, касанием или с геймпада. Во время скриптов, переходов и осмотра карты клики не принимаются."),
        };
    }
}
