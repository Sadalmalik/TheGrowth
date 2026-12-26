using TheGrowth.Presentation.Cards;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Что под лучом указателя: ближайшая карта или объект сцены, который его останавливает
    /// (<see cref="IPointerObject.BlocksPointer"/>). Остальные коллайдеры - декорации, поле - и карты с
    /// <see cref="CardView.IsPointerTransparent"/> для луча прозрачны.
    /// </summary>
    internal sealed class PointerRaycaster
    {
        // Растет, если заполнен: попадания не отсортированы, ближайшее могло не войти
        private RaycastHit[] m_Hits = new RaycastHit[32];

        public PointerTarget Find(Ray ray, float maxDistance)
        {
            // Рука движется вместе с камерой, а физика сама обновляет коллайдеры только в FixedUpdate
            Physics.SyncTransforms();
            var count = Physics.RaycastNonAlloc(ray, m_Hits, maxDistance);
            while (count == m_Hits.Length)
            {
                m_Hits = new RaycastHit[m_Hits.Length * 2];
                count = Physics.RaycastNonAlloc(ray, m_Hits, maxDistance);
            }

            var found = default(PointerTarget);
            var min = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var hit = m_Hits[i];
                if (hit.distance >= min || !TryGetTarget(hit.collider, out PointerTarget target))
                    continue;

                found = target;
                min = hit.distance;
            }

            return found;
        }

        private static bool TryGetTarget(Collider collider, out PointerTarget target)
        {
            target = default;
            var card = collider.GetComponentInParent<CardView>();
            if (card != null)
            {
                target = new PointerTarget(card.Entity);
                return card.Entity != null && !card.IsPointerTransparent;
            }

            var pointerObject = collider.GetComponentInParent<IPointerObject>();
            if (pointerObject is not { BlocksPointer: true })
                return false;

            target = new PointerTarget(pointerObject);
            return true;
        }
    }
}
