using System;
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

        [Header("Follow")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds of lag behind the pointer right after the card is taken")]
        private float m_StartLag = 0.2f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds of lag behind the pointer later")]
        private float m_Lag = 0.04f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds from the start lag to the usual one")]
        private float m_CatchUpTime = 0.3f;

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
        public float StartLag => m_StartLag;
        public float Lag => m_Lag;
        public float CatchUpTime => m_CatchUpTime;
        public float TiltPerSpeed => m_TiltPerSpeed;
        public float MaxTilt => m_MaxTilt;
        public float TiltLag => m_TiltLag;
    }

    /// <summary>
    /// Движение карты за указателем: вначале с запаздыванием, дальше почти без него; наклон - по скорости, передний край вниз.
    /// Считает только положение и наклон, объекты сцены не меняет.
    /// </summary>
    public sealed class CardDragMotion
    {
        private readonly CardDragSettings m_Settings;
        private Vector3 m_Velocity;
        private Vector3 m_TiltVelocity;
        private Vector3 m_TiltAngles;
        private readonly Quaternion m_StartRotation;
        private float m_Time;

        // Мировые координаты: карта из руки разворачивается в плоскость поля
        public Pose Pose { get; private set; }

        public Quaternion Tilt => Quaternion.Euler(m_TiltAngles);

        public CardDragMotion(CardDragSettings settings, Pose start)
        {
            m_Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Pose = start;
            m_StartRotation = start.rotation;
        }

        public void Update(Vector3 target, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            m_Time += deltaTime;
            var progress = m_Settings.CatchUpTime > 0f ? m_Time / m_Settings.CatchUpTime : 1f;
            var lag = Mathf.Lerp(m_Settings.StartLag, m_Settings.Lag, progress);
            Pose = new Pose(
                Vector3.SmoothDamp(Pose.position, target, ref m_Velocity, lag, Mathf.Infinity, deltaTime),
                Quaternion.Slerp(m_StartRotation, Quaternion.identity, progress));

            var tilt = new Vector3(m_Velocity.z, 0f, -m_Velocity.x) * m_Settings.TiltPerSpeed;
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
