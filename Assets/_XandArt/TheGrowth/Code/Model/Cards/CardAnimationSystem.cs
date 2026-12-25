using System;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Ожидание анимаций карт в командах и раздаче (система сессии). Аниматор - у локации, область которой короче сессии:
    /// подключается при входе и отключается при выходе. Без аниматора (тесты, сцена без карт) ожиданий нет.
    /// </summary>
    public sealed class CardAnimationSystem : SharedObject
    {
        private ICardAnimator m_Animator;

        public void Attach(ICardAnimator animator)
        {
            if (m_Animator != null)
                throw new InvalidOperationException("Another card animator is attached");

            m_Animator = animator ?? throw new ArgumentNullException(nameof(animator));
        }

        public void Detach(ICardAnimator animator)
        {
            if (m_Animator == animator)
                m_Animator = null;
        }

        public override void Dispose()
        {
            m_Animator = null;
        }

        // Аниматор отключен во время ожидания (выход из локации, конец сессии) - OperationCanceledException
        public UniTask Wait(Entity entity)
        {
            return m_Animator != null ? WaitAsync(m_Animator.Wait(entity)) : UniTask.CompletedTask;
        }

        // false - анимацию прервала другая
        public async UniTask<bool> PlaySpine(Entity entity, string animation)
        {
            var animator = m_Animator;
            if (animator == null)
                return true;

            bool isCompleted = await animator.PlaySpine(entity, animation);
            CheckAttached(animator);
            return isCompleted;
        }

        public UniTask WaitDealInterval(Entity card)
        {
            return m_Animator != null ? WaitAsync(m_Animator.WaitDealInterval(card)) : UniTask.CompletedTask;
        }

        private async UniTask WaitAsync(UniTask animation)
        {
            var animator = m_Animator;
            await animation;
            CheckAttached(animator);
        }

        private void CheckAttached(ICardAnimator animator)
        {
            if (m_Animator != animator)
                throw new OperationCanceledException("The card animator is detached");
        }
    }
}
