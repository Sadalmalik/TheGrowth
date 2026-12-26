using System;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Graphs;
using TheGrowth.Presentation.Slots;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Осмотр карты (область локации), общий для устройств ввода: карта подлетает к камере, вращается и возвращается в свой слот.
    /// Осматривать можно карту лицом вверх, пока доступны действия с картами и ничего не взято. На время осмотра игровой ввод
    /// заблокирован - камера стоит, поле недоступно. Закончить может и UI: состояние - <see cref="CardInspection"/>. Модель
    /// карты, подлетев, один раз играет <see cref="InspectAnimation"/>.
    /// </summary>
    public sealed class CardInspector : SharedObject
    {
        // У модели ее может не быть
        public const string InspectAnimation = "Inspect";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private CardInspection m_Inspection;

        [Inject]
        private CardInteraction m_Interaction;

        [Inject]
        private SlotPresenter m_Presenter;

        [Inject]
        private InventoryHand m_Inventory;

        [Inject]
        private CardViewPool m_Cards;

        [Inject]
        private InputService m_Input;

        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        // Модель карту не тронет: идти может только фоновый показ, ввод заблокирован
        private Entity m_Card;

        private IDisposable m_InputBlock;
        private Vector2 m_Angles;

        private CardInspectSettings Settings => m_Cards.Config.Animations.Inspect;

        public bool IsOpen => m_Card != null;

        public override void Init()
        {
            m_Inspection.Changed += HandleInspectionChanged;
        }

        // false - карту осмотреть нельзя
        public bool TryOpen(Entity card, Camera camera)
        {
            if (IsOpen
                || card == null
                || !m_Interaction.IsActive
                || m_Interaction.Held != null
                || m_Inventory.IsHidden(card)
                || !card.TryGet<CardBrain>(out CardBrain brain)
                || !brain.IsFaceUp)
                return false;

            var view = m_Presenter.FindCard(card);
            if (view == null)
                return false;

            m_InputBlock = m_Input.Block(this);
            m_Interaction.Point(null);
            m_Card = card;
            m_Angles = Vector2.zero;
            m_Presenter.Hold(card);
            FlyToCameraAsync(view, camera).Forget();
            m_Inspection.Open(card);
            return true;
        }

        // Закрыт раньше, чем карта подлетела, - перемещение прервано возвратом
        private async UniTaskVoid FlyToCameraAsync(CardView view, Camera camera)
        {
            bool isCompleted = await view.MoveToWorld(GetPose(view, camera), m_Cards.Config.Animations.InspectIn);
            if (isCompleted)
                await view.PlaySpine(InspectAnimation);
        }

        // Лицом к камере, на расстоянии, с которого карта занимает заданную часть высоты экрана
        private Pose GetPose(CardView view, Camera camera)
        {
            var height = FieldConfig.GetCardSize(m_Content).y * view.transform.lossyScale.z;
            var distance = height / (2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * Settings.Height);
            var center = new Vector3(Settings.Center.x, Settings.Center.y, distance);
            var node = camera.transform;
            return new Pose(camera.ViewportToWorldPoint(center), Quaternion.LookRotation(node.up, -node.forward));
        }

        // Лицо следует за указателем; delta - в высотах экрана
        public void Rotate(Vector2 delta)
        {
            if (!IsOpen)
                return;

            m_Angles.x -= delta.x * Settings.RotationSpeed;
            m_Angles.y = Mathf.Clamp(m_Angles.y + delta.y * Settings.RotationSpeed, -Settings.MaxPitch, Settings.MaxPitch);
            m_Presenter.FindCard(m_Card).SetTilt(Quaternion.Euler(m_Angles.y, 0f, m_Angles.x));
        }

        public void Close()
        {
            m_Inspection.Close();
        }

        private void HandleInspectionChanged()
        {
            if (!IsOpen || m_Inspection.Card == m_Card)
                return;

            var card = m_Card;
            m_Card = null;
            m_InputBlock.Dispose();
            m_InputBlock = null;
            var view = m_Presenter.FindCard(card);
            if (view != null)
                view.StopSpine(InspectAnimation);

            m_Presenter.Release(card);
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            if (m_Inspection == null)
                return;

            if (IsOpen)
                m_Inspection.Close();

            m_Inspection.Changed -= HandleInspectionChanged;
        }
    }
}
