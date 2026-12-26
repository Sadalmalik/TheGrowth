using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;

namespace TheGrowth.Presentation.Expeditions
{
    /// <summary>
    /// Столбец карт из колоды выбранной локации (<see cref="LoadoutSystem.Location"/>) с тегом <see cref="Tag"/>: по одной на
    /// конфиг, в порядке строк колоды, без карты-заполнителя. Карты - только показ (<see cref="PreviewEntityRegistry"/>), их не взять
    /// и не осмотреть. Выбрана другая локация - прежние улетают к её месту (<see cref="LocationPlace"/>), новые вылетают из
    /// своего.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SlotLayout))]
    public sealed class LocationDeckView : MonoBehaviour, ILocationBehaviour
    {
        [SerializeField]
        [TagName]
        private string m_Tag;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LoadoutSystem m_Loadout;

        [Inject]
        private CardViewPool m_Pool;

        [Inject]
        private VariableCatalog m_Variables;

        [Inject]
        private LocationRoot m_Root;
#pragma warning restore CS0649

        private readonly List<CardView> m_Cards = new List<CardView>();

        // Летят к месту своей локации
        private readonly List<CardView> m_Leaving = new List<CardView>();

        private SlotLayout m_Layout;

        // Чьи карты показаны; null - локация не выбрана
        private LocationModel m_Location;

        public string Tag => m_Tag;

        // Показанные карты по порядку раскладки
        public IReadOnlyList<CardView> Cards => m_Cards;

        public void OnLocationInit()
        {
            m_Layout = GetComponent<SlotLayout>();
            m_Loadout.Changed += HandleLoadoutChanged;
            m_Location = m_Loadout.Location;
            CreateCards();
            for (var i = 0; i < m_Cards.Count; i++)
                m_Cards[i].PlaceAt(GetPose(i));
        }

        // Освобождение карты завершает ее полет, а он меняет список
        public void OnLocationDispose()
        {
            m_Loadout.Changed -= HandleLoadoutChanged;
            foreach (var card in m_Cards.Concat(m_Leaving).ToArray())
                m_Pool.Release(card);

            m_Cards.Clear();
            m_Leaving.Clear();
            m_Location = null;
        }

        private void HandleLoadoutChanged()
        {
            if (m_Loadout.Location == m_Location)
                return;

            RemoveCards();
            m_Location = m_Loadout.Location;
            CreateCards();
            var place = FindPlace();
            for (var i = 0; i < m_Cards.Count; i++)
            {
                if (place != null)
                    m_Cards[i].transform.position = place.transform.position;

                m_Cards[i].MoveTo(GetPose(i), m_Pool.Config.Animations.Move);
            }
        }

        private void CreateCards()
        {
            var deck = m_Location != null ? m_Location.Deck : null;
            if (deck == null)
                return;

            var entities = new PreviewEntityRegistry(m_Variables);
            foreach (var model in GetModels(deck))
            {
                if (!TryCreate(entities, model, out CardView card))
                    continue;

                card.SetSortingOrder(m_Layout.GetSortingOrder(m_Cards.Count));
                m_Cards.Add(card);
            }
        }

        // Ошибка вьюхи не должна прерывать выбор локации и вход в хаб
        private bool TryCreate(PreviewEntityRegistry entities, EntityModel model, out CardView card)
        {
            card = null;
            try
            {
                card = m_Pool.Get(entities.Create(model), transform);

                // Летит над местами локаций
                card.IsPointerTransparent = true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            return card != null;
        }

        private IEnumerable<EntityModel> GetModels(DeckModel deck)
        {
            return deck.Entries
                .Where(entry => entry.IsValid && entry.Model.HasTag(m_Tag))
                .Select(entry => entry.Model)
                .Distinct();
        }

        private Pose GetPose(int index)
        {
            return m_Layout.GetPose(index, m_Cards.Count, m_Pool.Config.Thickness);
        }

        // Места на экране может не быть - карты исчезают сразу
        private void RemoveCards()
        {
            var place = FindPlace();
            foreach (var card in m_Cards)
            {
                if (place != null)
                    LeaveAsync(card, place).Forget();
                else
                    m_Pool.Release(card);
            }

            m_Cards.Clear();
        }

        private async UniTaskVoid LeaveAsync(CardView card, LocationPlace place)
        {
            m_Leaving.Add(card);
            await card.MoveToWorld(
                new Pose(place.transform.position, transform.rotation),
                m_Pool.Config.Animations.Move);

            // Локация закрыта раньше - вьюха уже освобождена
            if (m_Leaving.Remove(card))
                m_Pool.Release(card);
        }

        // Место показанной локации; нет - null
        private LocationPlace FindPlace()
        {
            return m_Root.Behaviours
                .OfType<LocationPlace>()
                .FirstOrDefault(place => place.Location == m_Location);
        }

        // Только тесты
        internal void SetTag(string tag)
        {
            m_Tag = tag;
        }
    }
}
