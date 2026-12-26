using TheGrowth.Architecture.IOC;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using UnityEngine;

namespace TheGrowth.Presentation.Expeditions
{
    /// <summary>
    /// Кнопка начала экспедиции - объект сцены, который запускает её скриптом. С текущим выбором начать нельзя
    /// (<see cref="LoadoutSystem.CanStartExpedition(out string)"/>) - объект не нажимается, картинка затемнена.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SceneObjectView))]
    public sealed class ExpeditionStartButton : MonoBehaviour, ILocationBehaviour
    {
        [SerializeField]
        [Tooltip("Its color is darkened while the expedition can't be started")]
        private SpriteRenderer m_Picture;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LoadoutSystem m_Loadout;

        [Inject]
        private SlotSystem m_Slots;

        [Inject]
        private CardViewPool m_Cards;
#pragma warning restore CS0649

        private SceneObjectView m_View;

        // Цвет доступной
        private Color m_Color;

        public SpriteRenderer Picture => m_Picture;

        public void OnLocationInit()
        {
            m_View = GetComponent<SceneObjectView>();
            m_Color = m_Picture.color;
            m_Loadout.Changed += UpdateLocked;
            m_Slots.Moved += HandleMoved;
            UpdateLocked();
        }

        public void OnLocationDispose()
        {
            m_Loadout.Changed -= UpdateLocked;
            m_Slots.Moved -= HandleMoved;
        }

        // Выбранная карта могла покинуть инвентарь: выбор при этом не меняется
        private void HandleMoved(EntityMoved moved)
        {
            UpdateLocked();
        }

        private void UpdateLocked()
        {
            bool canStart = m_Loadout.CanStartExpedition(out _);
            m_View.IsLocked = !canStart;
            m_Picture.color = canStart ? m_Color : m_Color * m_Cards.Config.DimmedColor;
        }

        // Только тесты
        internal void Set(SpriteRenderer picture)
        {
            m_Picture = picture;
        }
    }
}
