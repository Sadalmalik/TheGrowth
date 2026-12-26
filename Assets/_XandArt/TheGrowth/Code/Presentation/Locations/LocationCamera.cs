using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Камера области: движется в плоскости области (<see cref="CameraArea"/>), когда указатель или точка геймпада
    /// (<see cref="GamepadCursor"/>) у края экрана, и с клавиатуры; палец сдвигает её вместе с плоскостью (<see cref="Drag"/>).
    /// Не выходит за границы. Область камеру не поворачивает. Ввод заблокирован (<see cref="InputService"/>) - камера
    /// останавливается. Компонент - на корне камеры; рука и всё, что стоит на экране, - под <see cref="ScreenNode"/>.
    /// Создаёт её <see cref="LocationAreas"/>, у неактивной области она выключена.
    /// </summary>
    // До CardPointer и CardGamepad - взятая карта не отстает от указателя на кадр
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    public sealed class LocationCamera : MonoBehaviour, ILocationBehaviour
    {
        // Частота, для которой задано затухание
        private const float DampingRate = 60f;

        // Объекты экрана собраны для камеры с этим углом на этом расстоянии от нее
        private const float ScreenFieldOfView = 20f;
        private const float ScreenDistance = 24f;

        [SerializeField]
        private Camera m_Camera;

        [SerializeField]
        [Tooltip("Parent of the screen objects; set only z, the scale is calculated to keep their size on the screen")]
        private Transform m_ScreenNode;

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

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private InputService m_Input;

        [Inject]
        private GamepadCursor m_Cursor;
#pragma warning restore CS0649

        private readonly Plane[] m_Frustum = new Plane[6];

        private InputAction m_MoveAction;

        // Координаты области
        private Vector3 m_Velocity;

        public Camera Camera => m_Camera;
        public Transform ScreenNode => m_ScreenNode;
        public CameraArea Area { get; private set; }

        // Видимая ширина плоскости ScreenNode в его координатах; высота у любой камеры одна
        public float ScreenWidth => GetScreenHeight(ScreenDistance, ScreenFieldOfView) * m_Camera.aspect;

        internal void Initialize(CameraArea area)
        {
            Area = area;
            MoveTo(Vector3.zero);
            m_ScreenNode.localScale = Vector3.one * GetScreenScale(m_ScreenNode.localPosition.z, m_Camera.fieldOfView);
        }

        // Масштаб, с которым объекты экрана занимают ту же часть его высоты
        internal static float GetScreenScale(float distance, float fieldOfView)
        {
            return GetScreenHeight(distance, fieldOfView) / GetScreenHeight(ScreenDistance, ScreenFieldOfView);
        }

        private static float GetScreenHeight(float distance, float fieldOfView)
        {
            return 2f * distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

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
            MoveTo(Area.ToLocal(transform.position) + m_Velocity * deltaTime);
        }

        // Точка плоскости, которая была на экране под from, оказывается под to; у границы камера останавливается, инерции нет
        public void Drag(Vector2 from, Vector2 to)
        {
            if (m_Input.IsBlocked
                || !Area.TryGetPoint(m_Camera.ScreenPointToRay(from), height: 0f, out Vector3 start)
                || !Area.TryGetPoint(m_Camera.ScreenPointToRay(to), height: 0f, out Vector3 end))
                return;

            m_Velocity = Vector3.zero;
            MoveTo(Area.ToLocal(transform.position) + start - end);
        }

        // Видны ли границы, хотя бы частично, из ближайшего к ним положения камеры в области
        public bool CanSee(Bounds bounds)
        {
            var nearest = Area.ToWorld(Area.Clamp(Area.ToLocal(bounds.center)));

            // Сдвигается не камера, а границы - навстречу
            bounds.center -= nearest - transform.position;
            GeometryUtility.CalculateFrustumPlanes(m_Camera, m_Frustum);
            return GeometryUtility.TestPlanesAABB(m_Frustum, bounds);
        }

        private void MoveTo(Vector3 point)
        {
            transform.position = Area.ToWorld(Area.Clamp(point));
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
    }
}
