using System;
using System.Collections.Generic;
using TheGrowth.Architecture.IOC;

namespace TheGrowth.Core.Content
{
    /// <summary>
    /// Доступ к контенту по типу и строковому ID. Регистрируется в глобальном контейнере (ассет
    /// <see cref="ContentRegistry"/>); статического доступа нет. Поиск по типу включает наследников:
    /// <c>Get&lt;CardModel&gt;</c> находит и <c>HeroCard : CardModel</c>.
    /// </summary>
    public interface IContentRegistry : ISharedInterface
    {
        // Все конфиги реестра (пропавшие ссылки - null)
        IReadOnlyList<ContentAsset> Assets { get; }

        // Все файлы скриптов реестра
        IReadOnlyList<ScriptFileEntry> Scripts { get; }

        bool TryGet<T>(string id, out T asset) where T : ContentAsset;

        // Конфиг по ID; нет - KeyNotFoundException
        T Get<T>(string id) where T : ContentAsset;

        // Конфиги типа T и его наследников, в порядке реестра
        IReadOnlyList<T> GetAll<T>() where T : ContentAsset;

        // Конфиг типа type (или наследника) по ID
        bool TryGet(Type type, string id, out ContentAsset asset);

        // Объект - тот самый конфиг реестра, что находится по его типу и ID
        bool Contains(ContentAsset asset);

        bool TryGetScript(string id, out ScriptFileEntry script);
    }
}
