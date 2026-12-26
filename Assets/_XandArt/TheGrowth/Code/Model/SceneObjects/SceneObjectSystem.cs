using System.Collections.Generic;
using System.Linq;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Entities;

namespace TheGrowth.Model.SceneObjects
{
    /// <summary>
    /// Объекты сцены (система сессии): одна сущность на каждый конфиг вида <see cref="EntityKind.SceneObject"/>, живёт всю
    /// игру, в том числе когда её сцена не загружена. Недостающие создаются при готовности сессии - одинаково в новой игре и
    /// после загрузки сейва, в котором объекта ещё не было. Сущности и их состояние хранит <see cref="EntityRegistry"/>.
    /// </summary>
    public sealed class SceneObjectSystem : SharedObject, ISessionReady
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private EntityRegistry m_Entities;

        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        private readonly List<Entity> m_Objects = new List<Entity>();

        // В порядке реестра контента: не зависит от того, когда объект появился в игре
        public IReadOnlyList<Entity> Objects => m_Objects;

        // Конфиг не объекта сцены или не из реестра контента - null
        public Entity Find(EntityModel model)
        {
            return m_Objects.Find(entity => entity.Model == model);
        }

        public void OnSessionReady()
        {
            foreach (var model in m_Content.GetAll<EntityModel>())
            {
                if (model.Kind != EntityKind.SceneObject)
                    continue;

                var saved = m_Entities.Entities.FirstOrDefault(entity => entity.Model == model);
                m_Objects.Add(saved ?? Create(model));
            }
        }

        private Entity Create(EntityModel model)
        {
            var entity = m_Entities.Instantiate(model);
            m_Entities.NotifyCreated(entity);
            return entity;
        }
    }
}
