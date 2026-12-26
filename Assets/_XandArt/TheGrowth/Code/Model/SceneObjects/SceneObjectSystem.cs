using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Locations;

namespace TheGrowth.Model.SceneObjects
{
    /// <summary>
    /// Объекты сцены (система сессии): одна сущность на каждый конфиг вида <see cref="EntityKind.SceneObject"/>, живёт всю
    /// игру, в том числе когда её сцена не загружена. Недостающие создаются при готовности сессии - одинаково в новой игре и
    /// после загрузки сейва, в котором объекта ещё не было. Сущности и их состояние хранит <see cref="EntityRegistry"/>.
    /// Секции скриптов объектов - хуки (<see cref="SceneObjectHooks"/>) и игровые события - вызывает <see cref="InvokeHook"/>.
    /// </summary>
    public sealed class SceneObjectSystem : SharedObject, ISessionReady
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private EntityRegistry m_Entities;

        [Inject]
        private IContentRegistry m_Content;

        [Inject]
        private ScriptRunner m_Runner;

        [Inject]
        private IScriptLibrary m_Library;

        [Inject]
        private LocationSystem m_Locations;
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

        // Есть ли секция в файле скрипта объекта
        public bool HasHook(Entity entity, string section)
        {
            return TryGetHook(entity, section, out _);
        }

        /// <summary>
        /// Секция файла скрипта объекта с <c>[active object]</c> - отдельный запуск (<see cref="ScriptRunner.Run"/>), выход из
        /// локации его отменяет. Файла или секции нет - ничего.
        /// </summary>
        /// <param name="data">Данные события в контексте запуска.</param>
        public UniTask InvokeHook(Entity entity, string section, params IContextData[] data)
        {
            if (!TryGetHook(entity, section, out ScriptFile file))
                return UniTask.CompletedTask;

            var context = m_Runner.RootContext.With(data).With(new ActiveObject(entity));
            return m_Runner.Run(file, section, context, m_Locations.Scope);
        }

        private bool TryGetHook(Entity entity, string section, out ScriptFile file)
        {
            file = null;
            var id = entity.Model.ScriptId;
            return !string.IsNullOrEmpty(id) && m_Library.TryGetFile(id, out file) && file.TryGetSection(section, out _);
        }

        private Entity Create(EntityModel model)
        {
            var entity = m_Entities.Instantiate(model);
            m_Entities.NotifyCreated(entity);
            return entity;
        }
    }
}
