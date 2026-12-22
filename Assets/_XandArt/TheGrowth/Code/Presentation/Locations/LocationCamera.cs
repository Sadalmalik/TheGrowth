using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Камера локации: движется над полем в плоскости XZ, когда указатель или точка геймпада (<see cref="GamepadCursor"/>) у
    /// края экрана, и с клавиатуры; палец сдвигает её вместе с полем (<see cref="Drag"/>). Не выходит за границы.
    /// Компонент - на корне камеры: рука и всё, что стоит на экране, - его дочерние объекты. Ввод заблокирован
    /// (<see cref="InputService"/>) - камера останавливается.
    /// </summary>
    // До CardPointer и CardGamepad - взятая карта не отстает от указателя на кадр
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    public sealed class LocationCamera : MonoBehaviour, ILocationBehaviour
    {
        // Частота, для которой задано затухание
        private const float DampingRate = 60f;

        [SerializeField]
        private Camera m_Camera;

        [SerializeField]
        [Tooltip("Width in pixels at 1080p of the screen edge that moves the camera")]
        private Vector2 m_EdgePadding = new Vector2(50f, 50f);

        [Header("Movement")]
        [SerializeField]
        [Min(0f)]
        private float m_MaxVelocity = 10f;

        [SerializeField]
        [Min(0f)]
        private float m_Acceleration = 100f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Part of the velocity lost per 1/60 second")]
        private float m_Damping = 0.03f;

        [Header("Borders")]
        [SerializeField]
        [Tooltip("Center of the area the camera moves in, world X and Z")]
        private Vector2 m_BordersCenter;

        [SerializeField]
        private Vector2 m_BordersSize = new Vector2(24f, 20f);

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private InputService m_Input;

        [Inject]
        private GamepadCursor m_Cursor;
#pragma warning restore CS0649

        private InputAction m_MoveAction;
        private Vector3 m_Velocity;

        public Camera Camera => m_Camera;

        public void OnLocationInit()
        {
            m_MoveAction = new InputAction("Camera Move", InputActionType.Value);
            m_MoveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            m_MoveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            m_MoveAction.Enable();
        }

        public void OnLocationDispose()
        {
            m_MoveAction.Dispose();
            m_MoveAction = null;
        }

        private void Update()
        {
            if (m_MoveAction == null || m_Input.IsBlocked)
            {
                m_Velocity = Vector3.zero;
                return;
            }

            Move(GetDirection(), Time.deltaTime);
        }

        internal void Move(Vector2 direction, float deltaTime)
        {
            m_Velocity *= Mathf.Pow(1f - m_Damping, deltaTime * DampingRate);
            m_Velocity += new Vector3(direction.x, 0f, direction.y) * (m_Acceleration * deltaTime);
            m_Velocity = Vector3.ClampMagnitude(m_Velocity, m_MaxVelocity);
            transform.position = ClampToBorders(transform.position + m_Velocity * deltaTime);
        }

        // Точка поля, которая была на экране под from, оказывается под to; у границы камера останавливается, инерции нет
        public void Drag(Vector2 from, Vector2 to)
        {
            if (m_Input.IsBlocked
                || !TryGetFieldPoint(from, out Vector3 start)
                || !TryGetFieldPoint(to, out Vector3 end))
                return;

            m_Velocity = Vector3.zero;
            transform.position = ClampToBorders(transform.position + start - end);
        }

        // Поле - плоскость y = 0
        private bool TryGetFieldPoint(Vector2 position, out Vector3 point)
        {
            var ray = m_Camera.ScreenPointToRay(position);
            bool isHit = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance);
            point = ray.GetPoint(distance);
            return isHit;
        }

        private Vector2 GetDirection()
        {
            var keys = m_MoveAction.ReadValue<Vector2>();
            if (keys != Vector2.zero)
                return keys;

            var screen = new Vector2(Screen.width, Screen.height);
            var padding = m_EdgePadding * (screen.y / 1080f);
            if (m_Cursor.Position is { } position)
                return m_Cursor.IsFollowed ? GetEdgeDirection(position, screen, padding) : Vector2.zero;

            // Палец двигает камеру сам, край экрана - не для него
            var pointer = Pointer.current;
            if (pointer == null || pointer is Touchscreen || !Application.isFocused)
                return Vector2.zero;

            return GetEdgeDirection(pointer.position.ReadValue(), screen, padding);
        }

        // Направление от края экрана: 0 вне полосы padding, 1 у самого края; указатель вне экрана - ноль
        internal static Vector2 GetEdgeDirection(Vector2 pointer, Vector2 screen, Vector2 padding)
        {
            if (pointer.x < 0f
                || pointer.y < 0f
                || pointer.x > screen.x
                || pointer.y > screen.y)
                return Vector2.zero;

            return new Vector2(
                GetEdgeDirection(pointer.x, screen.x, padding.x),
                GetEdgeDirection(pointer.y, screen.y, padding.y));
        }

        private static float GetEdgeDirection(float pointer, float size, float padding)
        {
            if (pointer < padding)
                return pointer / padding - 1f;

            return pointer > size - padding ? (pointer - size) / padding + 1f : 0f;
        }

        private Vector3 ClampToBorders(Vector3 position)
        {
            var extents = m_BordersSize * 0.5f;
            position.x = Mathf.Clamp(position.x, m_BordersCenter.x - extents.x, m_BordersCenter.x + extents.x);
            position.z = Mathf.Clamp(position.z, m_BordersCenter.y - extents.y, m_BordersCenter.y + extents.y);
            return position;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireCube(
                new Vector3(m_BordersCenter.x, 0f, m_BordersCenter.y),
                new Vector3(m_BordersSize.x, 0.5f, m_BordersSize.y));
        }
    }
}
