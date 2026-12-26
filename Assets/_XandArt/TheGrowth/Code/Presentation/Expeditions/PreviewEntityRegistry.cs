using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Entities;

namespace TheGrowth.Presentation.Expeditions
{
    /// <summary>
    /// Карты только для показа, вне сессии: их нет в реестре сессии, слотах и сейве, события о них не идут, скрипты не
    /// выполняются. В контейнере не регистрируется: там <see cref="IEntityRegistry"/> - реестр сессии.
    /// </summary>
    internal sealed class PreviewEntityRegistry : IEntityRegistry
    {
        private readonly Dictionary<int, Entity> m_Entities = new Dictionary<int, Entity>();
        private readonly VariableCatalog m_Variables;

        public PreviewEntityRegistry(VariableCatalog variables)
        {
            m_Variables = variables;
        }

        // Карта лицом вверх
        public Entity Create(EntityModel model)
        {
            var schema = new EntityVariableSchema(model, m_Variables);
            var entity = new Entity(this, m_Entities.Count + 1, model, schema);
            entity.Get<CardBrain>()?.SetFaceUp(true);
            m_Entities.Add(entity.InstanceId, entity);
            return entity;
        }

        public bool TryGet(int instanceId, out Entity entity)
        {
            return m_Entities.TryGetValue(instanceId, out entity);
        }

        public bool Contains(Entity entity)
        {
            return entity != null && TryGet(entity.InstanceId, out Entity found) && found == entity;
        }

        public Entity GetOwner(Entity entity)
        {
            return null;
        }

        public IReadOnlyList<Entity> GetModifiers(Entity entity)
        {
            return Array.Empty<Entity>();
        }
    }
}
