using System.Collections.Generic;
using UnityEngine;

namespace TheGrowth.Architecture.Utils
{
    public static class ColliderUtils
    {
        // Общие границы коллайдеров; false - включенных среди них нет
        public static bool TryGetBounds(IReadOnlyList<Collider> colliders, out Bounds bounds)
        {
            bounds = default;
            bool isFound = false;
            foreach (var collider in colliders)
            {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                    continue;

                if (isFound)
                    bounds.Encapsulate(collider.bounds);
                else
                    bounds = collider.bounds;

                isFound = true;
            }

            return isFound;
        }
    }
}
