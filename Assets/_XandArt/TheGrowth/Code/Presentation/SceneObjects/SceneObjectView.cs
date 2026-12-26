using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Model.SceneObjects;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SpineModels;
using UnityEngine;

namespace TheGrowth.Presentation.SceneObjects
{
    /// <summary>
    /// Вьюха объекта сцены: персонаж или предмет, который стоит в сцене локации под её корнем. При входе в локацию
    /// подключается к сущности своего конфига и показывает её состояние. Место сущности другое - объект сцены выключен,
    /// место не задано - включён.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneObjectView : MonoBehaviour, ILocationBehaviour, ISceneObjectView
    {
        [SerializeField]
        [ModelKind(EntityKind.SceneObject)]
        private EntityModel m_Model;

        [SerializeField]
        [Tooltip("Place name for the 'place' command; the view is shown while the object is there or has no place")]
        private string m_Place;

        [SerializeField]
        [Tooltip("Spine model of the object, empty for a picture")]
        private SpineAnimator m_Spine;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SceneObjectSystem m_Objects;
#pragma warning restore CS0649

        // null - вьюха не подключена
        private SceneObject m_Object;

        public EntityModel Model => m_Model;
        public string Place => m_Place;

        // Анимация в выключенной ветке иерархии не идет, ждать ее нельзя
        public bool IsShown => gameObject.activeInHierarchy;

        public void OnLocationInit()
        {
            var entity = m_Objects.Find(m_Model);
            if (entity == null)
            {
                Debug.LogError($"[Objects] '{name}' has no scene object config from the content registry", this);
                return;
            }

            m_Object = entity.GetRequired<SceneObject>();
            m_Object.Attach(this);
            ApplyVisible(m_Object.IsInPlace(this));
        }

        public void SetVisible(bool isVisible)
        {
            if (gameObject.activeSelf != isVisible)
                ApplyVisible(isVisible);
        }

        private void ApplyVisible(bool isVisible)
        {
            gameObject.SetActive(isVisible);
            if (m_Spine == null)
                return;

            if (isVisible)
                m_Spine.Show(m_Object);
            else
                m_Spine.Clear();
        }

        public bool HasAnimation(string animation)
        {
            return m_Spine != null && m_Spine.HasAnimation(animation);
        }

        public UniTask<bool> PlaySpine(string animation)
        {
            return m_Spine != null ? m_Spine.Play(animation) : UniTask.FromResult(true);
        }

        public void OnLocationDispose()
        {
            if (m_Object == null)
                return;

            m_Object.Detach(this);
            m_Object = null;
            if (m_Spine != null)
                m_Spine.Clear();
        }

        // Только тесты
        internal void Set(EntityModel model, string place, SpineAnimator spine)
        {
            m_Model = model;
            m_Place = place;
            m_Spine = spine;
        }
    }
}
