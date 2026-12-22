using TheGrowth.Architecture.ProceduralAnim;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Анимации карт: профили по местам, где они играют, и настройки перетаскивания. Профиль не задан: реакции нет, перемещение
    /// линейное за <see cref="MoveTime"/>. Ассет - в <c>Content/Animations/</c>, ссылка - в <see cref="CardViewConfig"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Animations/Card Animation Set", fileName = "CardAnimationSet")]
    public sealed class CardAnimationSet : ScriptableObject
    {
        [Header("Movement")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Duration of a movement without a profile; 0 - at once")]
        private float m_MoveTime = 0.25f;

        [SerializeField]
        [Tooltip("The card moves to another slot")]
        private AnimationProfile m_Move;

        [SerializeField]
        [Tooltip("The dragged card returns to its slot")]
        private AnimationProfile m_Return;

        [SerializeField]
        [Tooltip("Cards of the slot give place to a card or close the gap")]
        private AnimationProfile m_Shift;

        [Header("Hover")]
        [SerializeField]
        [Tooltip("Shift of the card under the pointer: y - up from the slot, z - to the top of the picture")]
        private Vector3 m_HoverOffset = new Vector3(0f, 0.3f, 0.3f);

        [SerializeField]
        [Tooltip("No profile - the card does not react to the pointer")]
        private AnimationProfile m_HoverIn;

        [SerializeField]
        private AnimationProfile m_HoverOut;

        [Header("Drag")]
        [SerializeField]
        [Tooltip("Looped reaction of cards on the slots where the dragged card can be placed")]
        private AnimationProfile m_Target;

        [SerializeField]
        private CardDragSettings m_Drag = new CardDragSettings();

        public float MoveTime => m_MoveTime;
        public AnimationProfile Move => m_Move;
        public AnimationProfile Return => m_Return;
        public AnimationProfile Shift => m_Shift;
        public Vector3 HoverOffset => m_HoverOffset;
        public AnimationProfile HoverIn => m_HoverIn;
        public AnimationProfile HoverOut => m_HoverOut;
        public AnimationProfile Target => m_Target;
        public CardDragSettings Drag => m_Drag;

        // Только тесты: перемещения без длительности
        internal void SetInstant()
        {
            m_MoveTime = 0f;
        }
    }
}
