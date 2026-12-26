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
    /// место не задано - включён. Для наведения и клика (<see cref="SceneObjectInteraction"/>) под вьюхой нужен коллайдер. Под
    /// указателем модель Spine играет <see cref="SpineAnimator.FocusAnimation"/>, картинка - <see cref="PictureHover"/>.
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

        [SerializeField]
        [Tooltip("Reaction of a picture to the pointer; empty - no reaction or a Spine model")]
        private PictureHover m_Picture;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SceneObjectSystem m_Objects;
#pragma warning restore CS0649

        // null - вьюха не подключена
        private SceneObject m_Object;

        // Под вьюхой, в том числе невидимые без рендерера
        private Collider[] m_Colliders;

        private bool m_IsHovered;

        public EntityModel Model => m_Model;
        public string Place => m_Place;
        public PictureHover Picture => m_Picture;

        // Вьюха не подключена - null
        public Entity Entity => m_Object?.Entity;

        public bool HasHover => m_Picture != null || m_Spine != null && m_Spine.HasAnimation(SpineAnimator.FocusAnimation);

        // Анимация в выключенной ветке иерархии не идет, ждать ее нельзя
        public bool IsShown => gameObject.activeInHierarchy;

        // Видна и отвечает на клик или наведение; остальные объекты для указателя - декорации
        public bool IsInteractive
            => IsShown && Entity != null && (HasHover || m_Objects.HasHook(Entity, SceneObjectHooks.OnClicked));

        public void OnLocationInit()
        {
            var entity = m_Objects.Find(m_Model);
            if (entity == null)
            {
                Debug.LogError($"[Objects] '{name}' has no scene object config from the content registry", this);
                return;
            }

            m_Colliders = GetComponentsInChildren<Collider>(includeInactive: true);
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
            ResetHover();
            gameObject.SetActive(isVisible);
            if (m_Spine == null)
                return;

            if (isVisible)
                m_Spine.Show(m_Object);
            else
                m_Spine.Clear();
        }

        // Без анимации; у модели наведение сбрасывает SpineAnimator.Clear
        private void ResetHover()
        {
            m_IsHovered = false;
            if (m_Picture != null)
                m_Picture.Clear();
        }

        // Уже в этом состоянии - ничего
        public void SetHovered(bool isHovered)
        {
            if (m_IsHovered == isHovered)
                return;

            m_IsHovered = isHovered;
            if (m_Spine != null)
                m_Spine.SetFocused(isHovered);

            if (m_Picture != null)
                m_Picture.SetHovered(isHovered);
        }

        // Секции OnClicked в скрипте нет - ничего; принимаются ли клики, проверяет вызывающий
        public void Click()
        {
            m_Objects.InvokeHook(Entity, SceneObjectHooks.OnClicked).Forget();
        }

        // Границы всех коллайдеров; false - включенных коллайдеров нет
        public bool TryGetBounds(out Bounds bounds)
        {
            bounds = default;
            bool isFound = false;
            foreach (var collider in m_Colliders)
            {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                    continue;

                if (isFound)
                    bounds.Encapsulate(collider.bounds);
                else
                    bounds = collider.bounds;

                isFound = true;
            }

            return isFound;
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

            ResetHover();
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

        // Только тесты
        internal void Set(PictureHover picture)
        {
            m_Picture = picture;
        }
    }
}
