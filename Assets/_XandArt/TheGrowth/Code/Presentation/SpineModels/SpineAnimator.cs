using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Spine;
using Spine.Unity;
using TheGrowth.Model.Entities;
using UnityEngine;
using Animation = Spine.Animation;
using Physics = Spine.Physics;
using Random = UnityEngine.Random;

namespace TheGrowth.Presentation.SpineModels
{
    /// <summary>
    /// Анимации модели Spine на одной дорожке. Основа крутится постоянно: <see cref="FocusAnimation"/>, пока модель под
    /// указателем (если у неё есть такая анимация), иначе анимация покоя сущности (<see cref="ISpineAnimated.Idle"/>), нет её
    /// в модели - начальная. Поверх - разовая (<see cref="Play"/>): прерывает основу и прежнюю разовую, после неё - текущая
    /// основа. Плавность переходов - Default Mix в SkeletonData. Показ начинает <see cref="Show"/>, заканчивает
    /// <see cref="Clear"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpineAnimator : MonoBehaviour
    {
        // У модели ее может не быть
        public const string FocusAnimation = "Select";

        private const int Track = 0;

        [SerializeField]
        private SkeletonAnimation m_Model;

        [SerializeField]
        [SpineAnimation(dataField: nameof(m_Model))]
        [Tooltip("Looped while nothing else plays; a script can change it with 'spine set'")]
        private string m_InitialIdle;

        [SerializeField]
        [SpineSlot(dataField: nameof(m_Model))]
        [Tooltip("Slots of the model that are never drawn, like its own card frame")]
        private string[] m_HiddenSlots = Array.Empty<string>();

        // Показанная сущность; показа нет - null
        private ISpineAnimated m_State;

        private bool m_IsFocused;

        // Идущая разовая анимация и ее ожидание; нет - null
        private TrackEntry m_Playing;
        private UniTaskCompletionSource<bool> m_Completion;

        public string InitialIdle => m_InitialIdle;
        public IReadOnlyList<string> HiddenSlots => m_HiddenSlots;
        public bool HasModel => Data != null;

        private SkeletonData Data
            => m_Model != null && m_Model.SkeletonDataAsset != null
                ? m_Model.SkeletonDataAsset.GetSkeletonData(quiet: true)
                : null;

        // Работает и у префаба
        public bool HasAnimation(string animation)
        {
            return Find(animation) != null;
        }

        public bool HasSlot(string slotName)
        {
            return Data?.FindSlot(slotName) != null;
        }

        private Animation Find(string animation)
        {
            return string.IsNullOrEmpty(animation) ? null : Data?.FindAnimation(animation);
        }

        // Начать показ с чистого состояния
        public void Show(ISpineAnimated state)
        {
            Clear();
            m_State = state;
            m_State.IdleChanged += HandleIdleChanged;
            if (!HasModel)
                return;

            m_Model.UpdateLocal += HideSlots;
            PlayBase();

            // Одинаковые модели рядом не должны двигаться синхронно
            var entry = m_Model.AnimationState.GetTrack(Track);
            if (entry != null)
                entry.TrackTime = Random.value * entry.Animation.Duration;

            // Физика не должна отвечать на смену позы и перенос модели из прежнего места
            m_Model.Update(0f);
            ((SkeletonRenderer)m_Model.Renderer).ResetLastPositionAndRotation();
            m_Model.Skeleton.UpdateWorldTransform(Physics.Reset);
        }

        // Закончить показ: ожидание завершено, поза исходная
        public void Clear()
        {
            var completion = m_Completion;
            m_Completion = null;
            m_Playing = null;
            m_IsFocused = false;
            if (m_State != null)
                m_State.IdleChanged -= HandleIdleChanged;

            m_State = null;
            if (HasModel)
            {
                m_Model.UpdateLocal -= HideSlots;
                m_Model.Initialize(overwrite: false);
                m_Model.ClearState();
            }

            completion?.TrySetResult(true);
        }

        // Анимация может вернуть слоту картинку, поэтому каждый кадр
        private void HideSlots(ISkeletonRenderer model)
        {
            foreach (var slotName in m_HiddenSlots)
            {
                var slot = model.Skeleton.FindSlot(slotName);
                if (slot != null)
                    slot.Pose.Attachment = null;
            }
        }

        // На цвет умножается вся модель; Clear его не сбрасывает
        public void SetColor(Color color)
        {
            if (HasModel)
                m_Model.Skeleton.SetColor(color.r, color.g, color.b, color.a);
        }

        // Разовую анимацию не прерывает: новая - после нее
        private void HandleIdleChanged(ISpineAnimated state)
        {
            UpdateBase();
        }

        // Модель под указателем; разовую анимацию не прерывает
        public void SetFocused(bool isFocused)
        {
            m_IsFocused = isFocused;
            UpdateBase();
        }

        private void UpdateBase()
        {
            if (m_Playing == null)
                PlayBase();
        }

        private void PlayBase()
        {
            var animation = FindBase();
            if (animation == null)
                return;

            var state = m_Model.AnimationState;
            if (state.GetTrack(Track) is not { Loop: true } current || current.Animation != animation)
                state.SetAnimation(Track, animation, loop: true);
        }

        private Animation FindBase()
        {
            var focus = m_IsFocused ? Find(FocusAnimation) : null;
            return focus ?? Find(m_State.Idle) ?? Find(m_InitialIdle);
        }

        // Один раз; false - прервана, true - доиграла, показ закончен или анимации нет
        public UniTask<bool> Play(string animation)
        {
            var found = Find(animation);
            if (found == null)
                return UniTask.FromResult(true);

            var interrupted = m_Completion;
            var completion = new UniTaskCompletionSource<bool>();
            m_Completion = completion;
            m_Playing = m_Model.AnimationState.SetAnimation(Track, found, loop: false);
            m_Playing.Complete += HandleComplete;
            interrupted?.TrySetResult(false);
            return completion.Task;
        }

        // Прерванная анимация тоже доигрывает - пока смешивается с новой
        private void HandleComplete(TrackEntry entry)
        {
            if (entry == m_Playing)
                Finish(isCompleted: true);
        }

        // Прервать разовую анимацию с этим именем
        public void Stop(string animation)
        {
            if (m_Playing != null && m_Playing.Animation.Name == animation)
                Finish(isCompleted: false);
        }

        private void Finish(bool isCompleted)
        {
            var completion = m_Completion;
            m_Completion = null;
            m_Playing = null;
            PlayBase();
            completion.TrySetResult(isCompleted);
        }
    }
}
