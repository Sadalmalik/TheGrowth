using System.Linq;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.Utils;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using UnityEngine;

namespace TheGrowth.Presentation.Expeditions
{
    /// <summary>
    /// Место локации на экране старта экспедиции: картинка локации (<see cref="LocationModel.Picture"/>). Локация закреплена за
    /// местом; пока она не открыта (<see cref="OpenLocationsSystem"/>), объект выключен. Клик выбирает локацию
    /// (<see cref="LoadoutSystem.SetLocation"/>), невыбранные затемнены. Для клика под местом нужен коллайдер.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocationPlace : MonoBehaviour, ILocationBehaviour, IPointerObject
    {
        [SerializeField]
        private LocationModel m_Location;

        [SerializeField]
        [Tooltip("Shows the picture of the location; its color is darkened while the location is not selected")]
        private SpriteRenderer m_Picture;

        [SerializeField]
        [Tooltip("Reaction to the pointer; empty - no reaction")]
        private PictureHover m_Hover;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LoadoutSystem m_Loadout;

        [Inject]
        private OpenLocationsSystem m_OpenLocations;

        [Inject]
        private CardViewPool m_Cards;
#pragma warning restore CS0649

        private Collider[] m_Colliders;

        // Цвет выбранной
        private Color m_Color;

        public LocationModel Location => m_Location;
        public SpriteRenderer Picture => m_Picture;
        public PictureHover Hover => m_Hover;
        public bool BlocksPointer => IsInteractive;
        public bool IsInteractive => gameObject.activeInHierarchy;

        public void OnLocationInit()
        {
            m_Colliders = GetComponentsInChildren<Collider>(includeInactive: true);
            m_Color = m_Picture.color;
            m_Picture.sprite = m_Location != null ? m_Location.Picture : null;
            m_OpenLocations.Changed += UpdateOpen;
            m_Loadout.Changed += UpdateColor;
            UpdateOpen();
            UpdateColor();
        }

        public void OnLocationDispose()
        {
            m_OpenLocations.Changed -= UpdateOpen;
            m_Loadout.Changed -= UpdateColor;
            ClearHover();
        }

        private void UpdateOpen()
        {
            bool isOpen = m_OpenLocations.Locations.Contains(m_Location);
            if (!isOpen)
                ClearHover();

            gameObject.SetActive(isOpen);
        }

        private void ClearHover()
        {
            if (m_Hover != null)
                m_Hover.Clear();
        }

        private void UpdateColor()
        {
            bool isSelected = m_Loadout.Location == m_Location;
            m_Picture.color = isSelected ? m_Color : m_Color * m_Cards.Config.DimmedColor;
        }

        public void SetHovered(bool isHovered)
        {
            if (m_Hover != null)
                m_Hover.SetHovered(isHovered);
        }

        public void Click()
        {
            m_Loadout.SetLocation(m_Location);
        }

        public bool TryGetBounds(out Bounds bounds)
        {
            return ColliderUtils.TryGetBounds(m_Colliders, out bounds);
        }

        // Только тесты
        internal void Set(LocationModel location, SpriteRenderer picture, PictureHover hover = null)
        {
            m_Location = location;
            m_Picture = picture;
            m_Hover = hover;
        }
    }
}
