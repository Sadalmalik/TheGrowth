using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Entities;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Вьюха карты - одна для всех мест. Карта лежит в плоскости XZ лицом вверх (+Y), верх картинки - к +Z. Узлы вложены и
    /// анимируются независимо: корень - перемещение, <see cref="Reaction"/> - реакции на месте, <see cref="Tilt"/> - наклон,
    /// <see cref="Flip"/> - переворот. Вид - компонент <see cref="CardVisual"/>; без него - заглушка с ID. Привязывает и
    /// отвязывает <see cref="CardViewPool"/>. В своём префабе карты (<see cref="CardVisualSettings.Prefab"/>) слои и тексты
    /// могут быть не заданы.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class CardView : MonoBehaviour
    {
        // Вокруг длинной оси карты
        private const float FaceDownAngle = 180f;

        [Header("Nodes")]
        [SerializeField]
        private Transform m_Reaction;

        [SerializeField]
        private Transform m_Tilt;

        [SerializeField]
        private Transform m_Flip;

        [Header("Face")]
        [SerializeField]
        private SpriteRenderer m_Background;

        [SerializeField]
        private SpriteRenderer m_Picture;

        [SerializeField]
        private SpriteRenderer m_Frame;

        [SerializeField]
        private TMP_Text m_Number;

        [SerializeField]
        [Tooltip("Text of a card without the visual component: its id.")]
        private TMP_Text m_Stub;

        [SerializeField]
        [Tooltip("Material of the background of a window card, with the mask and the proportions of this prefab.")]
        private Material m_WindowMaterial;

        // Значения префаба на время показа карты
        private Material m_BackgroundMaterial;
        private int m_FrameOrder;

        private VariableDeclaration m_NumberVariable;
        private CardBrain m_Brain;
        private CardAnimationSet m_Animations;
        private FlipWave m_FlipWave;

        // Идущие анимации, которых ждет модель (сдвиг в слоте, наведение и повтор реакции к ним не относятся)
        private int m_AnimationCount;
        private UniTaskCompletionSource m_Idle;

        // Последнее перемещение - из тех, которых ждет модель
        private bool m_IsMovementAwaited;

        public Transform Reaction => m_Reaction;
        public Transform Tilt => m_Tilt;
        public Transform Flip => m_Flip;
        public bool HasNodes => m_Reaction != null && m_Tilt != null && m_Flip != null;
        public Material WindowMaterial => m_WindowMaterial;

        // Едет; карта, которая еще ждет очереди сдвига, стоит
        public bool IsMoving => MovementAnimator.IsPlaying && !MovementAnimator.IsDelayed;

        // Один аниматор на узел
        private NodeAnimator m_MovementAnimator;
        private NodeAnimator MovementAnimator => m_MovementAnimator ??= new NodeAnimator(transform);

        private NodeAnimator m_ReactionAnimator;
        private NodeAnimator ReactionAnimator => m_ReactionAnimator ??= new NodeAnimator(m_Reaction);

        private NodeAnimator m_TiltAnimator;
        private NodeAnimator TiltAnimator => m_TiltAnimator ??= new NodeAnimator(m_Tilt);

        private NodeAnimator m_FlipAnimator;
        private NodeAnimator FlipAnimator => m_FlipAnimator ??= new NodeAnimator(m_Flip);

        // Показываемая карта; вьюха свободна - null
        public Entity Entity { get; private set; }

        internal void Bind(Entity entity, CardViewConfig config, VariableCatalog variables, FlipWave flipWave)
        {
            if (Entity != null)
                throw new InvalidOperationException($"{name} already shows {Entity}");

            Entity = entity ?? throw new ArgumentNullException(nameof(entity));
            m_Animations = config.Animations;
            m_FlipWave = flipWave;
            var visual = entity.Get<CardVisual>()?.Settings;
            var background = visual?.Background;
            SetSprite(m_Background, background != null ? background : config.DefaultBackground);
            SetSprite(m_Picture, visual?.Picture);
            SetSprite(m_Frame, visual?.Frame);
            ApplyLayerOverrides(visual);
            SetText(m_Stub, visual == null ? entity.Model.Id : null);

            m_NumberVariable = FindNumberVariable(entity, visual, variables);
            UpdateNumber();
            entity.Variables.Changed += HandleVariableChanged;

            m_Brain = entity.Get<CardBrain>();
            if (m_Brain != null)
                m_Brain.FaceChanged += HandleFaceChanged;

            SetFaceUp(m_Brain?.IsFaceUp ?? true);
        }

        private void HandleFaceChanged(CardBrain brain)
        {
            // Не дождалась очереди и снова повернута стороной, которую показывает
            if (FlipAnimator.IsDelayed)
            {
                CancelFlipAsync().Forget();
                return;
            }

            // Очередь - только у стоящих карт: переворот на полпути не замирает, в полете карта переворачивается сразу
            bool isStanding = !FlipAnimator.IsPlaying && !IsMoving;
            var delay = isStanding ? m_FlipWave.TakeTurn() * m_Animations.FlipInterval : 0f;
            FlipAsync(brain.IsFaceUp, delay).Forget();
        }

        private void HandleVariableChanged(VariableChanged change)
        {
            if (change.Declaration == m_NumberVariable)
                UpdateNumber();
        }

        private void UpdateNumber()
        {
            SetText(m_Number, m_NumberVariable != null ? Entity.Variables.Get(m_NumberVariable).ToString() : null);
        }

        // null - у карты нет такой переменной, ошибку показывает валидатор контента
        private static VariableDeclaration FindNumberVariable(
            Entity entity,
            CardVisualSettings visual,
            VariableCatalog variables)
        {
            return !string.IsNullOrEmpty(visual?.NumberVariable)
                && variables.TryGet(visual.NumberVariable, out VariableDeclaration variable)
                && variable.Scope == VariableScope.Card
                && entity.Variables.Contains(variable)
                    ? variable
                    : null;
        }

        private static void SetSprite(SpriteRenderer layer, Sprite sprite)
        {
            if (layer == null)
                return;

            layer.sprite = sprite;
            layer.enabled = sprite != null;
        }

        // Слоев в своем префабе карты может не быть
        private void ApplyLayerOverrides(CardVisualSettings visual)
        {
            if (m_Background != null)
            {
                m_BackgroundMaterial = m_Background.sharedMaterial;
                if (visual is { ShowAsWindow: true })
                    m_Background.sharedMaterial = m_WindowMaterial;
            }

            if (m_Frame == null)
                return;

            m_FrameOrder = m_Frame.sortingOrder;
            if (visual is { ShowPictureOverFrame: true } && m_Picture != null)
                m_Frame.sortingOrder = m_Picture.sortingOrder - 1;
        }

        private void ResetLayerOverrides()
        {
            if (m_Background != null)
                m_Background.sharedMaterial = m_BackgroundMaterial;

            if (m_Frame != null)
                m_Frame.sortingOrder = m_FrameOrder;
        }

        private static void SetText(TMP_Text label, string text)
        {
            if (label == null)
                return;

            label.text = text;
            label.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        internal void Unbind()
        {
            if (Entity == null)
                return;

            Entity.Variables.Changed -= HandleVariableChanged;
            if (m_Brain != null)
                m_Brain.FaceChanged -= HandleFaceChanged;

            m_Brain = null;
            Entity = null;
            m_NumberVariable = null;
            MovementAnimator.Stop();
            ReactionAnimator.Stop();
            TiltAnimator.Stop();
            FlipAnimator.Stop();
            m_Animations = null;
            m_FlipWave = null;
            ResetLayerOverrides();
            ResetNode(transform);
            ResetNode(m_Reaction);
            ResetNode(m_Tilt);
            ResetNode(m_Flip);
        }

        private static void ResetNode(Transform node)
        {
            node.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            node.localScale = Vector3.one;
        }

        // Завершено, когда анимаций, которых ждет модель, не осталось. Прерванную сменяет новая: ожидание продолжается
        public UniTask WaitIdle()
        {
            return m_AnimationCount > 0
                ? (m_Idle ??= new UniTaskCompletionSource()).Task
                : UniTask.CompletedTask;
        }

        private void BeginAnimation()
        {
            m_AnimationCount++;
        }

        private void EndAnimation()
        {
            if (--m_AnimationCount > 0)
                return;

            var idle = m_Idle;
            m_Idle = null;
            idle?.TrySetResult();
        }

        // Место в координатах родителя, без анимации
        public void PlaceAt(Pose pose)
        {
            MovementAnimator.Stop();
            TiltAnimator.Stop();
            transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            m_Tilt.localRotation = Quaternion.identity;
        }

        public bool IsAt(Pose pose)
        {
            return transform.localPosition == pose.position && transform.localRotation == pose.rotation;
        }

        // Наклон после перетаскивания убирается, доехала - реакция land; профиль не задан - линейно за MoveTime
        public void MoveTo(Pose pose, AnimationProfile profile, AnimationProfile land = null)
        {
            ResetTilt();

            // В полете карта переворачивается сразу, а не по очереди
            if (FlipAnimator.IsDelayed)
                FlipAsync(m_Brain.IsFaceUp, delay: 0f).Forget();

            MoveAsync(pose, profile, land, delay: 0f, isAwaited: true).Forget();
        }

        // Сдвиг в слоте через delay секунд. Модель его не ждет, но прерванное им перемещение продолжает ждать до нового места
        public void ShiftTo(Pose pose, float delay)
        {
            bool isAwaited = m_IsMovementAwaited && MovementAnimator.IsPlaying;
            ResetTilt();
            MoveAsync(pose, m_Animations.Shift, land: null, delay, isAwaited).Forget();
        }

        public void CancelDelayedShift()
        {
            if (MovementAnimator.IsDelayed)
                MovementAnimator.Stop();
        }

        private void ResetTilt()
        {
            if (m_Tilt.localRotation != Quaternion.identity)
                TiltAnimator
                    .MoveTo(null, Vector3.zero, Quaternion.identity, m_Animations.MoveTime, CancellationToken.None)
                    .Forget();
        }

        private async UniTaskVoid MoveAsync(
            Pose pose,
            AnimationProfile profile,
            AnimationProfile land,
            float delay,
            bool isAwaited)
        {
            m_IsMovementAwaited = isAwaited;
            if (isAwaited)
                BeginAnimation();

            try
            {
                bool isCompleted = await MovementAnimator.MoveTo(
                    profile,
                    pose.position,
                    pose.rotation,
                    m_Animations.MoveTime,
                    CancellationToken.None,
                    delay);

                if (isCompleted)
                    await ReactionAnimator.React(land, CancellationToken.None);
            }
            finally
            {
                if (isAwaited)
                    EndAnimation();
            }
        }

        // Подъем на месте и поворот - один профиль; delay секунд карта видна прежней стороной
        private async UniTaskVoid FlipAsync(bool isFaceUp, float delay)
        {
            BeginAnimation();
            try
            {
                await FlipAnimator.MoveTo(
                    m_Animations.Flip,
                    Vector3.zero,
                    GetFlipRotation(isFaceUp),
                    m_Animations.MoveTime,
                    CancellationToken.None,
                    delay);
            }
            finally
            {
                EndAnimation();
            }
        }

        // Ожидание не завершается внутри события модели: за переворотом может начаться перемещение
        private async UniTaskVoid CancelFlipAsync()
        {
            BeginAnimation();
            try
            {
                FlipAnimator.Stop();
                await UniTask.Yield();
            }
            finally
            {
                EndAnimation();
            }
        }

        // Реакция, которую ждет модель; прервана - тоже завершено
        public async UniTask Play(AnimationProfile profile)
        {
            BeginAnimation();
            try
            {
                await ReactionAnimator.React(profile, CancellationToken.None);
            }
            finally
            {
                EndAnimation();
            }
        }

        // Мировые координаты: карту ведет указатель, анимации перемещения прерываются
        public void Drag(Pose pose, Quaternion tilt)
        {
            MovementAnimator.Stop();
            TiltAnimator.Stop();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            m_Tilt.localRotation = tilt;
        }

        // Перемещение к месту в мировых координатах; родитель прежний
        public void MoveToWorld(Pose pose, AnimationProfile profile)
        {
            var parent = transform.parent;
            MoveTo(
                new Pose(
                    parent.InverseTransformPoint(pose.position),
                    Quaternion.Inverse(parent.rotation) * pose.rotation),
                profile);
        }

        // Наклон без анимации; снимает его следующее перемещение
        public void SetTilt(Quaternion tilt)
        {
            TiltAnimator.Stop();
            m_Tilt.localRotation = tilt;
        }

        // Приподнять карту под указателем или опустить; профиля наведения нет - карта не реагирует
        public void SetHovered(bool isHovered)
        {
            if (m_Animations.HoverIn == null)
                return;

            ReactionAnimator
                .MoveTo(
                    isHovered ? m_Animations.HoverIn : m_Animations.HoverOut,
                    isHovered ? m_Animations.HoverOffset : Vector3.zero,
                    Quaternion.identity,
                    m_Animations.MoveTime,
                    CancellationToken.None)
                .Forget();
        }

        // Реакция на месте; loop - до StopReaction
        public void React(AnimationProfile profile, bool loop = false)
        {
            StopReaction();
            ReactionAnimator.React(profile, CancellationToken.None, loop).Forget();
        }

        public void StopReaction()
        {
            ReactionAnimator.Stop();
            ResetNode(m_Reaction);
        }

        // Без анимации
        public void SetFaceUp(bool isFaceUp)
        {
            m_Flip.localRotation = GetFlipRotation(isFaceUp);
        }

        public static Quaternion GetFlipRotation(bool isFaceUp)
        {
            return Quaternion.Euler(0f, 0f, isFaceUp ? 0f : FaceDownAngle);
        }

        // Порядок рисования карты целиком; 0 - по расстоянию до камеры
        public void SetSortingOrder(int order)
        {
            GetComponent<SortingGroup>().sortingOrder = order;
        }
    }
}
