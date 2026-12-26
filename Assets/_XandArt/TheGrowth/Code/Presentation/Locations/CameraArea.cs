using TheGrowth.Presentation.SceneObjects;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Область сцены локации: комната или экран хаба, поле экспедиции. Плоскость, в которой движутся камера и взятая карта, -
    /// поворот объекта, как у карты и слота: вправо +X, вверх по экрану +Z, к зрителю +Y. Экран и поле - без поворота, комната,
    /// на которую смотрят сбоку, - поворот -90 по X. Масштаб объекта не учитывается.
    /// <para>Позиция объекта - старт камеры, центр и размер - границы. Стоит под корнем локации (<see cref="LocationRoot"/>);
    /// первая в иерархии область - стартовая. Камеру создаёт <see cref="LocationAreas"/>.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraArea : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Name for 'enter area' in scripts, required if the scene has several areas; the first area is the start")]
        private string m_Id;

        [SerializeField]
        [Tooltip("Camera prefab that looks at the plane of this object; empty - the one from Location View Config")]
        private LocationCamera m_Camera;

        [SerializeField]
        [Tooltip("Center of the borders relative to this object: x - right, y - up; the camera starts at this object")]
        private Vector2 m_Center;

        [SerializeField]
        [Tooltip("Size of the borders; a camera that doesn't move needs size 0 and center 0")]
        private Vector2 m_Size = new Vector2(24f, 20f);

        [SerializeField]
        [Tooltip("Scene object that leads out of the area: Esc and B click it; empty - they open the pause")]
        private SceneObjectView m_Exit;

        // У единственной области сцены может быть пустым
        public string Id => m_Id;

        // null - камера типа локации
        public LocationCamera Camera => m_Camera;

        // null - выхода по Esc и B нет
        public SceneObjectView Exit => m_Exit;

        // Только область, созданная кодом, и тесты
        internal void Set(string id, Vector2 center, Vector2 size, LocationCamera camera = null)
        {
            m_Id = id;
            m_Center = center;
            m_Size = size;
            m_Camera = camera;
        }

        // Только тесты
        internal void SetExit(SceneObjectView exit)
        {
            m_Exit = exit;
        }

        // Ближайшая точка плоскости в границах; координаты области
        public Vector3 Clamp(Vector3 point)
        {
            var extents = m_Size * 0.5f;
            return new Vector3(
                Mathf.Clamp(point.x, m_Center.x - extents.x, m_Center.x + extents.x),
                0f,
                Mathf.Clamp(point.z, m_Center.y - extents.y, m_Center.y + extents.y));
        }

        // Точка луча на высоте height над плоскостью; координаты области
        public bool TryGetPoint(Ray ray, float height, out Vector3 point)
        {
            var direction = Quaternion.Inverse(transform.rotation) * ray.direction;
            var localRay = new Ray(ToLocal(ray.origin), direction);
            bool isHit = new Plane(Vector3.up, Vector3.up * height).Raycast(localRay, out float distance);
            point = localRay.GetPoint(distance);
            return isHit;
        }

        public Vector3 ToLocal(Vector3 point)
        {
            return Quaternion.Inverse(transform.rotation) * (point - transform.position);
        }

        public Pose ToLocal(Pose pose)
        {
            return new Pose(ToLocal(pose.position), Quaternion.Inverse(transform.rotation) * pose.rotation);
        }

        public Vector3 ToWorld(Vector3 point)
        {
            return transform.position + transform.rotation * point;
        }

        public Pose ToWorld(Pose pose)
        {
            return new Pose(ToWorld(pose.position), transform.rotation * pose.rotation);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(new Vector3(m_Center.x, 0f, m_Center.y), new Vector3(m_Size.x, 0.5f, m_Size.y));
            Gizmos.DrawWireSphere(Vector3.zero, 0.5f);
        }
    }
}
