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
        [Tooltip("Reaction of the card after it has come to another slot")]
        private AnimationProfile m_Land;

        [SerializeField]
        [Tooltip("The dragged card returns to its slot")]
        private AnimationProfile m_Return;

        [SerializeField]
        [Tooltip("Cards of the slot give place to a card or close the gap")]
        private AnimationProfile m_Shift;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Pause in seconds between shifted cards of a row, 0 - all at once; stacks ignore it")]
        private float m_ShiftInterval = 0.04f;

        [SerializeField]
        [Tooltip("Which card of a row shifts first; From Change - the neighbours of the removed or added card")]
        private ShiftOrder m_ShiftOrder = ShiftOrder.FromChange;

        [Header("Deal")]
        [SerializeField]
        [Tooltip("The card flies from the top of the deck")]
        private AnimationProfile m_Deal;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Pause in seconds between dealt cards")]
        private float m_DealInterval = 0.06f;

        [Header("In place")]
        [SerializeField]
        [Tooltip("The card turns over; the position is a shift from its place")]
        private AnimationProfile m_Flip;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Pause in seconds between cards turned over at the same time, 0 - all at once")]
        private float m_FlipInterval = 0.05f;

        [SerializeField]
        [Tooltip("Reaction of a card created in a slot")]
        private AnimationProfile m_Appear;

        [SerializeField]
        [Tooltip("Reaction of a destroyed card, then its view is removed")]
        private AnimationProfile m_Disappear;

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
        [Tooltip("The taken card flies to the moving pointer, then stays exactly under it; scale and color are ignored")]
        private AnimationProfile m_Take;

        [SerializeField]
        [Tooltip("Looped reaction of cards on the slots where the dragged card can be placed")]
        private AnimationProfile m_Target;

        [SerializeField]
        private CardDragSettings m_Drag = new CardDragSettings();

        [Header("Inspect")]
        [SerializeField]
        [Tooltip("The card flies to the camera; back - as a dragged card returns")]
        private AnimationProfile m_InspectIn;

        [SerializeField]
        private CardInspectSettings m_Inspect = new CardInspectSettings();

        public float MoveTime => m_MoveTime;
        public AnimationProfile Move => m_Move;
        public AnimationProfile Land => m_Land;
        public AnimationProfile Return => m_Return;
        public AnimationProfile Shift => m_Shift;
        public float ShiftInterval => m_ShiftInterval;
        public ShiftOrder ShiftOrder => m_ShiftOrder;
        public AnimationProfile Deal => m_Deal;
        public float DealInterval => m_DealInterval;
        public AnimationProfile Flip => m_Flip;
        public float FlipInterval => m_FlipInterval;
        public AnimationProfile Appear => m_Appear;
        public AnimationProfile Disappear => m_Disappear;
        public Vector3 HoverOffset => m_HoverOffset;
        public AnimationProfile HoverIn => m_HoverIn;
        public AnimationProfile HoverOut => m_HoverOut;
        public AnimationProfile Take => m_Take;
        public AnimationProfile Target => m_Target;
        public CardDragSettings Drag => m_Drag;
        public AnimationProfile InspectIn => m_InspectIn;
        public CardInspectSettings Inspect => m_Inspect;

        // Только тесты: без длительностей
        internal void SetInstant()
        {
            m_MoveTime = 0f;
            m_DealInterval = 0f;
            SetFlipInterval(0f);
            SetShift(0f, ShiftOrder.FromChange);
        }

        // Только тесты
        internal void SetShift(float interval, ShiftOrder order)
        {
            m_ShiftInterval = interval;
            m_ShiftOrder = order;
        }

        // Только тесты
        internal void SetFlipInterval(float interval)
        {
            m_FlipInterval = interval;
        }
    }
}
