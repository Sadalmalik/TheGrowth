using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Entities;

namespace TheGrowth.Model.SceneObjects
{
    // Настройки обязательного компонента вида "объект сцены" (RequiredComponents)
    [Serializable]
    [ComponentKey("scene_object")]
    public sealed class SceneObjectSettings : ComponentSettings<SceneObject>
    {
    }

    /// <summary>
    /// Объект сцены в игре: место и анимация покоя. Вьюхи стоят в сценах, у одного объекта их может быть несколько;
    /// подключены только вьюхи загруженной сцены. Состояние в сейве - <see cref="SceneObjectSave"/> под ключом
    /// <c>scene_object</c>, только если скрипт его менял.
    /// </summary>
    public sealed class SceneObject : ComponentBehaviour<SceneObjectSettings, SceneObjectSave>, ISpineAnimated
    {
        private readonly List<ISceneObjectView> m_Views = new List<ISceneObjectView>();

        // Видны только вьюхи этого места; null - все
        public string Place { get; private set; }

        public string Idle { get; private set; }

        public event Action<ISpineAnimated> IdleChanged;

        // Пустое место - null
        public void SetPlace(string place)
        {
            var newPlace = string.IsNullOrEmpty(place) ? null : place;
            if (Place == newPlace)
                return;

            Place = newPlace;

            // Скрытие завершает ожидание анимации, и скрипт продолжается сразу: вьюхи нового места уже должны быть видны
            var views = m_Views.OrderByDescending(IsInPlace).ToList();
            foreach (var view in views)
                view.SetVisible(IsInPlace(view));
        }

        public bool IsInPlace(ISceneObjectView view)
        {
            return Place == null || Place == view.Place;
        }

        public void SetIdle(string name)
        {
            if (Idle == name)
                return;

            Idle = name;
            IdleChanged?.Invoke(this);
        }

        public void Attach(ISceneObjectView view)
        {
            m_Views.Add(view);
        }

        public void Detach(ISceneObjectView view)
        {
            m_Views.Remove(view);
        }

        // Объект не показан - его модель неизвестна, анимация считается существующей
        public bool HasAnimation(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            return m_Views.Any(view => view.HasAnimation(name)) || !m_Views.Any(view => view.IsShown);
        }

        // Во всех показанных вьюхах, до конца последней; false - хотя бы одну прервала другая анимация
        public async UniTask<bool> PlaySpine(string animation)
        {
            var plays = m_Views.Where(view => view.IsShown).Select(view => view.PlaySpine(animation));
            var results = await UniTask.WhenAll(plays);
            return results.All(isCompleted => isCompleted);
        }

        protected override SceneObjectSave WriteState()
        {
            return Idle != null || Place != null ? new SceneObjectSave { Idle = Idle, Place = Place } : null;
        }

        protected override void ReadState(SceneObjectSave state)
        {
            Idle = state.Idle;
            Place = state.Place;
        }
    }

    // DTO состояния SceneObject. Имена полей - ключи JSON: переименование поля - миграция
    public sealed class SceneObjectSave
    {
        public string Idle;
        public string Place;
    }
}
