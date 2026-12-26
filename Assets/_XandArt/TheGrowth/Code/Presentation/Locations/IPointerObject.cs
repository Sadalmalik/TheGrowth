using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Объект сцены, на который наводят указатель и который нажимают (мышь, касание, геймпад). Компонент стоит на объекте с
    /// коллайдером или выше.
    /// </summary>
    public interface IPointerObject
    {
        // Останавливает указатель: то, что за объектом, не нажать. false - объект для указателя прозрачен, как декорация
        bool BlocksPointer { get; }

        // Принимает наведение и клик
        bool IsInteractive { get; }

        // Вызывается каждый кадр, пока объект под указателем
        void SetHovered(bool isHovered);

        // Принимаются ли клики, проверяет вызывающий
        void Click();

        // Границы на сцене; false - коллайдеров нет, выбрать объект геймпадом нельзя
        bool TryGetBounds(out Bounds bounds);
    }
}
