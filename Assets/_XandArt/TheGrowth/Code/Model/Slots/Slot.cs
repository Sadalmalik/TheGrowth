using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Graphs;

namespace TheGrowth.Model.Slots
{
    /// <summary>
    /// Слот - место, куда кладутся одна или несколько сущностей (колода, рука, клетка поля, слот связи): упорядоченный
    /// список и правила. Меняет содержимое только <see cref="SlotSystem"/>; раскладка в слоте (стопка, веер) - забота вьюхи.
    /// Клетка поля помнит слот графа (теги, позиция), слот связи - связь графа.
    /// </summary>
    public sealed class Slot
    {
        private readonly List<Entity> m_Entities = new List<Entity>();

        internal Slot(string id, SlotRules rules, GraphSlot graphSlot = null, GraphLink graphLink = null)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("Slot id is empty", nameof(id));

            Id = id;
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            GraphSlot = graphSlot;
            GraphLink = graphLink;
        }

        public string Id { get; }

        public SlotRules Rules { get; }

        // Клетка поля: слот графа; не клетка - null
        public GraphSlot GraphSlot { get; }

        // Слот связи поля: связь графа; не слот связи - null
        public GraphLink GraphLink { get; }

        // Сущности по порядку (0 - низ стопки)
        public IReadOnlyList<Entity> Entities
            => m_Entities;

        public int Count
            => m_Entities.Count;

        public bool IsEmpty
            => m_Entities.Count == 0;

        // Емкость исчерпана (SlotRules.Capacity); слот без ограничения полным не бывает
        public bool IsFull
            => Rules.Capacity > 0 && m_Entities.Count >= Rules.Capacity;

        // Тег клетки поля (из графа); у остальных слотов тегов нет
        public bool HasTag(string tag)
        {
            return GraphSlot != null && GraphSlot.HasTag(tag);
        }

        public bool Contains(Entity entity)
        {
            return m_Entities.Contains(entity);
        }

        public int IndexOf(Entity entity)
        {
            return m_Entities.IndexOf(entity);
        }

        internal void Insert(int index, Entity entity)
        {
            m_Entities.Insert(index, entity);
        }

        internal void RemoveAt(int index)
        {
            m_Entities.RemoveAt(index);
        }

        public override string ToString()
        {
            return $"slot '{Id}'";
        }
    }
}
