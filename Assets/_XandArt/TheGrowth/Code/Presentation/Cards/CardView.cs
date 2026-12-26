using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Entities;
using TheGrowth.Presentation.SpineModels;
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

        [SerializeField]
        [Tooltip("Spine model of the card, can be empty")]
        private SpineAnimator m_Spine;

        // Значения префаба на время показа карты
        private Material m_BackgroundMaterial;
        private int m_FrameOrder;

        // Цвета префаба, пока карта затемнена
        private readonly Dictionary<SpriteRenderer, Color> m_ColorsByLayer = new Dictionary<SpriteRenderer, Color>();
        private readonly Dictionary<TMP_Text, Color> m_ColorsByLabel = new Dictionary<TMP_Text, Color>();
        private Color m_DimmedColor;
        private bool m_IsDimmed;

        private VariableDeclaration m_NumberVariable;
        private CardBrain m_Brain;
        private CardAnimationSet m_Animations;

        // Идущие анимации, которых ждет модель (сдвиг в слоте, наведение и повтор реакции к ним не относятся)
        private int m_AnimationCount;
        private UniTaskCompletionSource m_Idle;

        // Последнее перемещение - из тех, которых ждет модель
        private bool m_IsMovementAwaited;

        // Закрыта раскладкой: видна рубашка, какой бы стороной карта ни лежала в модели
        private bool m_IsCovered;

        public Transform Reaction => m_Reaction;
        public Transform Tilt => m_Tilt;
        public Transform Flip => m_Flip;
        public bool HasNodes => m_Reaction != null && m_Tilt != null && m_Flip != null;
        public Material WindowMaterial => m_WindowMaterial;
        public SpineAnimator Spine => m_Spine;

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

        // Указатель карту не видит; сбрасывается, когда вьюха освобождается
        public bool IsPointerTransparent { get; set; }

        private bool IsFaceShown => !m_IsCovered && (m_Brain?.IsFaceUp ?? true);

        internal void Bind(Entity entity, CardViewConfig config, VariableCatalog variables)
        {
            if (Entity != null)
                throw new InvalidOperationException($"{name} already shows {Entity}");

            Entity = entity ?? throw new ArgumentNullException(nameof(entity));
            m_Animations = config.Animations;
            m_DimmedColor = config.DimmedColor;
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

            m_Flip.localRotation = GetFlipRotation(IsFaceShown);
            if (m_Spine != null)
                m_Spine.Show(entity.GetRequired<CardVisual>());
        }

        private void HandleFaceChanged(CardBrain brain)
        {
            if (!m_IsCovered)
                FlipAsync(delay: 0f, isAwaited: true).Forget();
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

        // Лицо карты темнее или как в префабе
        public void SetDimmed(bool isDimmed)
        {
            if (m_IsDimmed == isDimmed)
                return;

            m_IsDimmed = isDimmed;
            if (isDimmed)
                Dim();
            else
                ResetColors();

            if (m_Spine != null)
                m_Spine.SetColor(isDimmed ? m_DimmedColor : Color.white);
        }

        // Слоев и текстов в своем префабе карты может не быть
        private void Dim()
        {
            foreach (var layer in new[] { m_Background, m_Picture, m_Frame })
            {
                if (layer == null)
                    continue;

                m_ColorsByLayer.Add(layer, layer.color);
                layer.color *= m_DimmedColor;
            }

            foreach (var label in new[] { m_Number, m_Stub })
            {
                if (label == null)
                    continue;

                m_ColorsByLabel.Add(label, label.color);
                label.color *= m_DimmedColor;
            }
        }

        private void ResetColors()
        {
            foreach (var (layer, color) in m_ColorsByLayer)
                layer.color = color;

            foreach (var (label, color) in m_ColorsByLabel)
                label.color = color;

            m_ColorsByLayer.Clear();
            m_ColorsByLabel.Clear();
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
            m_IsCovered = false;
            IsPointerTransparent = false;
            Entity = null;
            m_NumberVariable = null;
            MovementAnimator.Stop();
            ReactionAnimator.Stop();
            TiltAnimator.Stop();
            FlipAnimator.Stop();
            SetDimmed(false);
            if (m_Spine != null)
                m_Spine.Clear();

            m_Animations = null;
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
            transform.localScale = Vector3.one;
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

        // true - доехала, false - перемещение прервано
        private async UniTask<bool> MoveAsync(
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

                return isCompleted;
            }
            finally
            {
                if (isAwaited)
                    EndAnimation();
            }
        }

        // Закрыть карту рубашкой или показать стороной из модели через delay секунд; модель этого не ждет
        public void SetCovered(bool isCovered, float delay)
        {
            bool wasFaceShown = IsFaceShown;
            m_IsCovered = isCovered;
            bool isChanged = IsFaceShown != wasFaceShown;

            // Прежний поворот еще не начат: отменяется или получает новую задержку. Идущий сразу сменяется обратным
            bool isDelayed = FlipAnimator.IsDelayed;
            bool isTurning = FlipAnimator.IsPlaying && !isDelayed;
            if (isChanged && isDelayed)
                FlipAnimator.Stop();
            else if (isChanged || isDelayed)
                FlipAsync(isTurning ? 0f : delay, isAwaited: false).Forget();
        }

        // То же без анимации
        public void SetCoveredAtOnce(bool isCovered)
        {
            bool wasFaceShown = IsFaceShown;
            m_IsCovered = isCovered;
            if (IsFaceShown == wasFaceShown && !FlipAnimator.IsDelayed)
                return;

            FlipAnimator.Stop();
            ResetNode(m_Flip);
            m_Flip.localRotation = GetFlipRotation(IsFaceShown);
        }

        // К видимой стороне; подъем на месте и поворот - один профиль
        private async UniTaskVoid FlipAsync(float delay, bool isAwaited)
        {
            if (isAwaited)
                BeginAnimation();

            try
            {
                await FlipAnimator.MoveTo(
                    m_Animations.Flip,
                    Vector3.zero,
                    GetFlipRotation(IsFaceShown),
                    m_Animations.MoveTime,
                    CancellationToken.None,
                    delay);
            }
            finally
            {
                if (isAwaited)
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
        public void Drag(Pose pose, float scale, Quaternion tilt)
        {
            MovementAnimator.Stop();
            TiltAnimator.Stop();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            transform.localScale = Vector3.one * (scale / transform.parent.lossyScale.x);
            m_Tilt.localRotation = tilt;
        }

        // Перемещение к месту в мировых координатах, родитель прежний; true - доехала, false - прервано
        public UniTask<bool> MoveToWorld(Pose pose, AnimationProfile profile)
        {
            var parent = transform.parent;
            var target = new Pose(
                parent.InverseTransformPoint(pose.position),
                Quaternion.Inverse(parent.rotation) * pose.rotation);

            ResetTilt();
            return MoveAsync(target, profile, land: null, delay: 0f, isAwaited: true);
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

        // Карта под указателем: анимация модели, подъема нет
        public void SetFocused(bool isFocused)
        {
            if (m_Spine != null)
                m_Spine.SetFocused(isFocused);
        }

        // Анимация модели один раз; false - прервана, true - доиграла, вьюха отвязана или модели нет
        public UniTask<bool> PlaySpine(string animation)
        {
            return m_Spine != null ? m_Spine.Play(animation) : UniTask.FromResult(true);
        }

        // Прервать эту анимацию; идет другая - ничего
        public void StopSpine(string animation)
        {
            if (m_Spine != null)
                m_Spine.Stop(animation);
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
