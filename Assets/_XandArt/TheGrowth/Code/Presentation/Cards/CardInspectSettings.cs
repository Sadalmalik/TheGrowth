using System;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    // Место и вращение осматриваемой карты перед камерой
    [Serializable]
    public sealed class CardInspectSettings
    {
        [SerializeField]
        [Range(0.1f, 1f)]
        [Tooltip("Height of the card as a part of the screen height")]
        private float m_Height = 0.75f;

        [SerializeField]
        [Tooltip("Center of the card on the screen: 0, 0 - bottom left, 1, 1 - top right")]
        private Vector2 m_Center = new Vector2(0.36f, 0.5f);

        [SerializeField]
        [Min(0f)]
        [Tooltip("Degrees per screen height of the pointer movement")]
        private float m_RotationSpeed = 270f;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("Limit of the tilt up and down in degrees; around the vertical axis there is no limit")]
        private float m_MaxPitch = 60f;

        public float Height => m_Height;
        public Vector2 Center => m_Center;
        public float RotationSpeed => m_RotationSpeed;
        public float MaxPitch => m_MaxPitch;
    }
}
