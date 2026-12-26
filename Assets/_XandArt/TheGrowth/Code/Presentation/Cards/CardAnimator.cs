using System;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Cards;
using TheGrowth.Model.SceneObjects;
using TheGrowth.Presentation.Slots;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Ожидание анимаций карт локации для модели. Сами анимации запускает <see cref="SlotPresenter"/> по событиям модели,
    /// анимации моделей Spine - скрипты.
    /// Уничтожается раньше презентера: выход из локации отменяет ожидания, а не завершает их.
    /// </summary>
    public sealed class CardAnimator : SharedObject, ICardAnimator
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private CardAnimationSystem m_System;

        [Inject]
        private SlotPresenter m_Presenter;

        [Inject]
        private CardViewPool m_Cards;

        [Inject]
        private ILifetime m_Lifetime;
#pragma warning restore CS0649

        public override void Init()
        {
            m_System.Attach(this);
        }

        public UniTask Wait(Entity entity)
        {
            var view = m_Presenter.FindAnimatedCard(entity);
            return view != null ? view.WaitIdle() : UniTask.CompletedTask;
        }

        public UniTask<bool> PlaySpine(Entity entity, string animation)
        {
            if (entity.TryGet(out SceneObject sceneObject))
                return sceneObject.PlaySpine(animation);

            var view = m_Presenter.FindCard(entity);
            return view != null ? view.PlaySpine(animation) : UniTask.FromResult(true);
        }

        public UniTask WaitDealInterval(Entity card)
        {
            if (m_Presenter.FindCard(card) == null)
                return UniTask.CompletedTask;

            var interval = m_Cards.Config.Animations.DealInterval;
            return interval > 0f
                ? UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: m_Lifetime.Token)
                : UniTask.CompletedTask;
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            m_System?.Detach(this);
        }
    }
}
