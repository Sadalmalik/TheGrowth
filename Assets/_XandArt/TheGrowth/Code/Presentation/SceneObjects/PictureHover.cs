using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.ProceduralAnim;
using UnityEngine;

namespace TheGrowth.Presentation.SceneObjects
{
    /// <summary>
    /// Картинка под указателем: её узел сдвигается и поворачивается, как приоткрытая дверь, и потом возвращается. Узел -
    /// вложенный объект без коллайдера, иначе картинка уезжала бы из-под указателя. Масштаб узла - 1. Включает и сбрасывает
    /// владелец.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PictureHover : MonoBehaviour
    {
        // Движение без профиля, секунды
        private const float DefaultTime = 0.25f;

        [SerializeField]
        [Tooltip("Child with the picture that is moved under the pointer: scale 1, no colliders in it")]
        private Transform m_Node;

        [SerializeField]
        [Tooltip("Shift of the node under the pointer")]
        private Vector3 m_Offset;

        [SerializeField]
        [Tooltip("Rotation of the node under the pointer, like a door that opens a little")]
        private Vector3 m_Angles;

        [SerializeField]
        [Tooltip("Movement under the pointer; no profile - linear")]
        private AnimationProfile m_In;

        [SerializeField]
        [Tooltip("Return to the place; no profile - linear")]
        private AnimationProfile m_Out;

        // null - наведения еще не было, узел на своем месте
        private NodeAnimator m_Animator;
        private Pose m_Home;
        private bool m_IsHovered;

        public Transform Node => m_Node;

        // Уже в этом состоянии - ничего
        public void SetHovered(bool isHovered)
        {
            if (m_IsHovered == isHovered)
                return;

            m_IsHovered = isHovered;
            if (m_Animator == null)
            {
                m_Animator = new NodeAnimator(m_Node);
                m_Home = new Pose(m_Node.localPosition, m_Node.localRotation);
            }

            var profile = isHovered ? m_In : m_Out;
            var position = m_Home.position;
            var rotation = m_Home.rotation;
            if (isHovered)
            {
                position += m_Offset;
                rotation *= Quaternion.Euler(m_Angles);
            }

            m_Animator.MoveTo(profile, position, rotation, DefaultTime, CancellationToken.None).Forget();
        }

        // Сразу на свое место, без анимации
        public void Clear()
        {
            m_IsHovered = false;
            if (m_Animator == null)
                return;

            m_Animator.Stop();
            m_Node.SetLocalPositionAndRotation(m_Home.position, m_Home.rotation);
            m_Node.localScale = Vector3.one;
        }

        // Только тесты
        internal void Set(
            Transform node,
            Vector3 offset,
            Vector3 angles,
            AnimationProfile hoverIn,
            AnimationProfile hoverOut)
        {
            m_Node = node;
            m_Offset = offset;
            m_Angles = angles;
            m_In = hoverIn;
            m_Out = hoverOut;
        }
    }
}
