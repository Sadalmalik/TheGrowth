using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Раскладка сущностей в слоте на сцене: место каждой в координатах слота по её номеру. Карта лежит в плоскости XZ слота,
    /// верх картинки - к +Z, лицо - к +Y.
    /// </summary>
    public abstract class SlotLayout : MonoBehaviour
    {
        // Карты ряда сдвигаются по очереди, остальных раскладок - вместе
        public virtual bool IsRow => false;

        // Карты показаны рубашкой вверх, как бы они ни лежали в модели; меняется только вместе с местами карт
        public virtual bool IsFaceDown => false;

        // index 0 - нижняя карта
        public abstract Pose GetPose(int index, int count, float thickness);

        // Порядок рисования поверх соседних карт; 0 - по расстоянию до камеры
        public virtual int GetSortingOrder(int index)
        {
            return 0;
        }
    }
}
