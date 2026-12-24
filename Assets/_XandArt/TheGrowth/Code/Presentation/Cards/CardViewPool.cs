using System;
using System.Collections.Generic;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.MVVM;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Вьюхи карт локации (область локации): выдаёт вьюху, привязанную к карте, и забирает обратно; пул - на префаб (общий
    /// или свой у карты). Свободные вьюхи лежат выключенными под корнем локации и уходят вместе со сценой. При уничтожении
    /// области отвязывает все выданные.
    /// </summary>
    public sealed class CardViewPool : SharedObject
    {
        private readonly Dictionary<CardView, ViewPool<CardView>> m_Pools = new Dictionary<CardView, ViewPool<CardView>>();

        // Выданные вьюхи и их пулы
        private readonly Dictionary<CardView, ViewPool<CardView>> m_Active = new Dictionary<CardView, ViewPool<CardView>>();

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private IContentRegistry m_Content;

        [Inject]
        private VariableCatalog m_Variables;

        [Inject]
        private LocationRoot m_Root;
#pragma warning restore CS0649

        private readonly FlipWave m_FlipWave = new FlipWave();
        private CardViewConfig m_Config;

        // Локации без карт конфиг не нужен
        public CardViewConfig Config => m_Config != null ? m_Config : m_Config = CardViewConfig.Get(m_Content);

        public int CountActive => m_Active.Count;

        public override void Dispose()
        {
            foreach (var view in m_Active.Keys)
            {
                // При выходе из игры сцена может быть уничтожена раньше области
                if (view != null)
                    view.Unbind();
            }

            m_Active.Clear();
            m_Pools.Clear();
        }

        // Вьюха карты под родителем, в его начале координат
        public CardView Get(Entity card, Transform parent)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));

            var config = Config;
            var prefab = card.Get<CardVisual>()?.Settings?.Prefab;
            if (prefab == null)
                prefab = config.Prefab;

            if (!prefab.HasNodes)
                throw new InvalidOperationException($"{card}: the view prefab '{prefab.name}' has empty animation nodes");

            var pool = GetPool(prefab);
            var view = pool.Get(parent);
            m_Active.Add(view, pool);
            view.name = $"Card {card.InstanceId} {card.Model.Id}";
            view.Bind(card, config, m_Variables, m_FlipWave);
            return view;
        }

        private ViewPool<CardView> GetPool(CardView prefab)
        {
            if (!m_Pools.TryGetValue(prefab, out ViewPool<CardView> pool))
            {
                pool = new ViewPool<CardView>(prefab, m_Root.transform);
                m_Pools.Add(prefab, pool);
            }

            return pool;
        }

        public void Release(CardView view)
        {
            if (view == null || !m_Active.Remove(view, out ViewPool<CardView> pool))
                return;

            view.Unbind();
            pool.Release(view);
        }
    }
}
