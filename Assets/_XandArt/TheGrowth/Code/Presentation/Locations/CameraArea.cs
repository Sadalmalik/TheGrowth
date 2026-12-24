using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Место камеры в сцене локации: позиция объекта - старт, центр и размер - границы, в которых камера движется над полем.
    /// Стоит под корнем локации (<see cref="LocationRoot"/>). Камеру создаёт <see cref="LocationViewSpawner"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraArea : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Center of the borders, world X and Z; the camera starts at this object, but not outside the borders")]
        private Vector2 m_Center;

        [SerializeField]
        [Tooltip("Size of the borders; a camera that doesn't move needs size 0 and the center at this object")]
        private Vector2 m_Size = new Vector2(24f, 20f);

        public Vector3 StartPosition => transform.position;

        public Vector3 Clamp(Vector3 position)
        {
            var extents = m_Size * 0.5f;
            position.x = Mathf.Clamp(position.x, m_Center.x - extents.x, m_Center.x + extents.x);
            position.z = Mathf.Clamp(position.z, m_Center.y - extents.y, m_Center.y + extents.y);
            return position;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireCube(new Vector3(m_Center.x, 0f, m_Center.y), new Vector3(m_Size.x, 0.5f, m_Size.y));
            Gizmos.DrawWireSphere(StartPosition, 0.5f);
        }
    }
}
