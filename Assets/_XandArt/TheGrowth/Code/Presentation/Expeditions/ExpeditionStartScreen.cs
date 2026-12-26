using TheGrowth.Architecture.IOC;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Expeditions
{
    /// <summary>
    /// Экран старта экспедиции - область хаба, на которой стоит компонент. При входе в неё заполняет пустые позиции выбора
    /// (<see cref="LoadoutSystem.Fill"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraArea))]
    public sealed class ExpeditionStartScreen : MonoBehaviour, ILocationBehaviour
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LoadoutSystem m_Loadout;

        [Inject]
        private LocationSystem m_Locations;

        [Inject]
        private LocationAreas m_Areas;
#pragma warning restore CS0649

        private CameraArea m_Area;

        public void OnLocationInit()
        {
            m_Area = GetComponent<CameraArea>();
            m_Areas.ActiveChanged += HandleActiveAreaChanged;
            if (m_Areas.Active == m_Area)
                m_Loadout.Fill();
        }

        public void OnLocationDispose()
        {
            m_Areas.ActiveChanged -= HandleActiveAreaChanged;
        }

        // Уже при уходе из прежней области: ко входу, когда карты ложатся в столбцы, выбор готов
        private void HandleActiveAreaChanged()
        {
            if (m_Locations.Area == m_Area.Id)
                m_Loadout.Fill();
        }
    }
}
