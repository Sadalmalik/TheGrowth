using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Locations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Указатель (мышь или касание) над картами: наведение, нажатие берёт карту, отпускание кладёт, правая кнопка мыши
    /// отменяет. Взятую карту ведёт только устройство, которым она взята; прерванный ввод (потеря фокуса, отменённое касание,
    /// отключение устройства) возвращает карту. Стоит рядом с камерой локации. Указатель над UI карт не
    /// трогает, карта, отпущенная над UI, возвращается.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LocationCamera))]
    public sealed class CardPointer : MonoBehaviour, ILocationBehaviour
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private CardInteraction m_Interaction;
#pragma warning restore CS0649

        private Camera m_Camera;

        // Устройство, которым взята карта; карту взял не этот класс - null
        private Pointer m_Holder;

        public void OnLocationInit()
        {
            m_Camera = GetComponent<LocationCamera>().Camera;
        }

        public void OnLocationDispose()
        {
            m_Camera = null;
            m_Holder = null;
        }

        // До сброса кнопок при потере фокуса: он не должен считаться отпусканием
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && m_Holder != null)
                Cancel();
        }

        private void Cancel()
        {
            m_Holder = null;
            m_Interaction.Cancel();
        }

        private void Update()
        {
            if (m_Camera == null)
                return;

            if (m_Interaction.Held == null)
                TickFree(Pointer.current);
            else if (m_Holder != null)
                TickHeld();
        }

        private void TickFree(Pointer pointer)
        {
            m_Holder = null;
            if (pointer == null)
                return;

            var ray = GetRay(pointer);

            // У касания наведения нет: карта под пальцем - только пока он на экране
            bool isOver = pointer is not Touchscreen || pointer.press.isPressed;
            var card = isOver ? FindCard(ray) : null;
            m_Interaction.Point(card);
            if (pointer.press.wasPressedThisFrame && m_Interaction.TryTake(card))
                m_Holder = pointer;
        }

        private void TickHeld()
        {
            bool isReleased = !m_Holder.press.isPressed;
            if (IsCancelled(m_Holder) || isReleased && IsOverUI())
                Cancel();
            else if (isReleased)
                m_Interaction.Drop(GetRay(m_Holder));
            else
                m_Interaction.Update(GetRay(m_Holder), Time.deltaTime);
        }

        private static bool IsOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static bool IsCancelled(Pointer pointer)
        {
            return !pointer.added
                || pointer is Mouse mouse && mouse.rightButton.wasPressedThisFrame
                || pointer is Touchscreen touch && touch.primaryTouch.phase.ReadValue() == TouchPhase.Canceled;
        }

        private Ray GetRay(Pointer pointer)
        {
            return m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        }

        private static Entity FindCard(Ray ray)
        {
            if (IsOverUI())
                return null;

            // Рука движется вместе с камерой, а физика сама обновляет коллайдеры только в FixedUpdate
            Physics.SyncTransforms();
            if (!Physics.Raycast(ray, out RaycastHit hit))
                return null;

            var view = hit.collider.GetComponentInParent<CardView>();
            return view != null ? view.Entity : null;
        }
    }
}
