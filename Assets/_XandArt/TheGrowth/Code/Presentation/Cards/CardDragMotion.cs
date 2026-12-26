using System;
using TheGrowth.Architecture.ProceduralAnim;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    [Serializable]
    public sealed class CardDragSettings
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("Height of the dragged card above the field")]
        private float m_Height = 1.5f;

        [Header("Tilt")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Degrees per unit of speed")]
        private float m_TiltPerSpeed = 1.5f;

        [SerializeField]
        [Range(0f, 80f)]
        private float m_MaxTilt = 25f;

        [SerializeField]
        [Min(0f)]
        private float m_TiltLag = 0.08f;

        public float Height => m_Height;
        public float TiltPerSpeed => m_TiltPerSpeed;
        public float MaxTilt => m_MaxTilt;
        public float TiltLag => m_TiltLag;
    }

    /// <summary>
    /// Движение карты за указателем. Долёт: из позы, в которой карту взяли, к указателю по профилю; конец пути - текущая точка
    /// указателя. Масштаб за это время доходит до 1: карта с экрана может быть меньше карты в области. Дальше карта точно под
    /// указателем. Наклон - по скорости карты, передний край вниз. Все координаты - области
    /// (<see cref="Locations.CameraArea"/>): карта движется над её плоскостью и повёрнута, как лежащая в ней.
    /// Считает только положение, масштаб и наклон, объекты сцены не меняет.
    /// </summary>
    public sealed class CardDragMotion
    {
        private readonly CardDragSettings m_Settings;
        private readonly AnimationProfile m_Take;
        private readonly float m_TakeTime;
        private readonly Pose m_Start;
        private readonly float m_StartScale;
        private float m_Time;
        private Vector3 m_TiltVelocity;
        private Vector3 m_TiltAngles;

        // Карта из руки разворачивается в плоскость области
        public Pose Pose { get; private set; }

        // Относительно мира, а не родителя карты
        public float Scale { get; private set; }

        public Quaternion Tilt => Quaternion.Euler(m_TiltAngles);

        // take - профиль долета; null - линейно за defaultTime
        public CardDragMotion(
            CardDragSettings settings,
            AnimationProfile take,
            float defaultTime,
            Pose start,
            float startScale)
        {
            m_Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            m_Take = take;
            m_TakeTime = take != null ? take.time : defaultTime;
            m_Start = start;
            m_StartScale = startScale;
            Pose = start;
            Scale = startScale;
        }

        public void Update(Vector3 target, float deltaTime)
        {
            var previous = Pose.position;
            m_Time += deltaTime;
            bool isTaking = m_Time < m_TakeTime;
            Pose = isTaking ? GetTakePose(target, m_Time / m_TakeTime) : new Pose(target, Quaternion.identity);
            Scale = isTaking ? Mathf.Lerp(m_StartScale, 1f, m_Time / m_TakeTime) : 1f;

            if (deltaTime > 0f)
                UpdateTilt((Pose.position - previous) / deltaTime, deltaTime);
        }

        private Pose GetTakePose(Vector3 target, float progress)
        {
            if (m_Take == null)
                return new Pose(
                    Vector3.Lerp(m_Start.position, target, progress),
                    Quaternion.Slerp(m_Start.rotation, Quaternion.identity, progress));

            return new Pose(
                m_Take.EvaluatePosition(m_Start.position, target, progress),
                m_Take.EvaluateRotation(m_Start.rotation, Quaternion.identity, progress));
        }

        // Наклон ограничен до сглаживания - рывок указателя не держит карту наклоненной дольше обычного
        private void UpdateTilt(Vector3 velocity, float deltaTime)
        {
            var tilt = new Vector3(velocity.z, 0f, -velocity.x) * m_Settings.TiltPerSpeed;
            m_TiltAngles = Vector3.SmoothDamp(
                m_TiltAngles,
                Vector3.ClampMagnitude(tilt, m_Settings.MaxTilt),
                ref m_TiltVelocity,
                m_Settings.TiltLag,
                Mathf.Infinity,
                deltaTime);
        }
    }
}
