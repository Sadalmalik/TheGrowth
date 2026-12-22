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
    /// трогает, карта, отпущенная над UI, возвращается. Правая кнопка или долгое касание открытой карты - осмотр
    /// (<see cref="CardInspector"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LocationCamera))]
    public sealed class CardPointer : MonoBehaviour, ILocationBehaviour
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds a finger holds a card to inspect it")]
        private float m_LongPressTime = 0.5f;

        [SerializeField]
        [Range(0f, 0.1f)]
        [Tooltip("Part of the screen height; a longer movement is not a tap or a long press")]
        private float m_TapDistance = 0.015f;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private CardInteraction m_Interaction;

        [Inject]
        private CardInspector m_Inspector;

        [Inject]
        private GamepadCursor m_Cursor;
#pragma warning restore CS0649

        private Camera m_Camera;

        // Устройство, которым взята карта; карту взял не этот класс - null
        private Pointer m_Holder;

        private PressKind m_Press;
        private Vector2 m_PressPosition;
        private Vector2 m_LastPosition;
        private Vector2 m_Delta;
        private float m_PressTime;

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
            if (hasFocus)
                return;

            m_Press = PressKind.None;
            if (m_Holder != null)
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

            var pointer = m_Holder ?? Pointer.current;
            TickPress(pointer);
            if (m_Inspector.IsOpen)
                TickInspect(pointer);
            else if (m_Interaction.Held == null)
                TickFree(Pointer.current);
            else if (m_Holder != null)
                TickHeld();
            else if (pointer != null && (pointer.press.wasPressedThisFrame || IsRightPressed(pointer)))
                // Карту держит геймпад: нажатие возвращает ее, дальше управляет указатель
                m_Interaction.Cancel();
        }

        private void TickPress(Pointer pointer)
        {
            if (pointer == null || IsInterrupted(pointer))
            {
                m_Press = PressKind.None;
                return;
            }

            var position = pointer.position.ReadValue();
            m_Delta = pointer.press.wasPressedThisFrame ? Vector2.zero : position - m_LastPosition;
            m_LastPosition = position;
            if (pointer.press.wasPressedThisFrame)
            {
                m_Press = IsOverUI() ? PressKind.None : PressKind.Tap;
                m_PressPosition = position;
                m_PressTime = Time.unscaledTime;
            }
            else if (m_Press == PressKind.Tap
                && Vector2.Distance(position, m_PressPosition) > m_TapDistance * Screen.height)
            {
                m_Press = PressKind.Drag;
            }
        }

        private void TickInspect(Pointer pointer)
        {
            if (pointer == null)
                return;

            if (IsRightPressed(pointer) || m_Press == PressKind.Tap && pointer.press.wasReleasedThisFrame)
                m_Inspector.Close();
            else if (m_Press == PressKind.Drag && pointer.press.isPressed)
                m_Inspector.Rotate(m_Delta / Screen.height);
        }

        private void TickFree(Pointer pointer)
        {
            m_Holder = null;
            if (pointer == null || m_Cursor.Position != null && !IsUsed(pointer))
                return;

            m_Cursor.Clear();
            var ray = GetRay(pointer);

            // У касания наведения нет: карта под пальцем - только пока он на экране
            bool isOver = pointer is not Touchscreen || pointer.press.isPressed;
            var card = isOver ? FindCard(ray) : null;
            if ((IsRightPressed(pointer) || IsLongPress(pointer)) && TryInspect(card))
                return;

            m_Interaction.Point(card);
            if (pointer.press.wasPressedThisFrame && m_Interaction.TryTake(card))
                m_Holder = pointer;
        }

        // Стоящий указатель выбору с геймпада не мешает
        private bool IsUsed(Pointer pointer)
        {
            return m_Delta != Vector2.zero || pointer.press.isPressed || IsRightPressed(pointer);
        }

        private void TickHeld()
        {
            bool isReleased = !m_Holder.press.isPressed;
            if (IsCancelled(m_Holder) || isReleased && IsOverUI())
                Cancel();
            else if (isReleased)
                m_Interaction.Drop(GetRay(m_Holder));
            else if (IsLongPress(m_Holder))
                InspectHeld();
            else
                m_Interaction.Update(GetRay(m_Holder), Time.deltaTime);
        }

        private void InspectHeld()
        {
            var card = m_Interaction.Held;
            Cancel();
            TryInspect(card);
        }

        private bool TryInspect(Entity card)
        {
            if (!m_Inspector.TryOpen(card, m_Camera))
                return false;

            // Отпускание этого нажатия осмотр не закрывает, а палец может сразу вращать карту
            m_Press = PressKind.Drag;
            return true;
        }

        private bool IsLongPress(Pointer pointer)
        {
            return m_Press == PressKind.Tap
                && pointer is Touchscreen
                && pointer.press.isPressed
                && Time.unscaledTime - m_PressTime >= m_LongPressTime;
        }

        private static bool IsRightPressed(Pointer pointer)
        {
            return pointer is Mouse mouse && mouse.rightButton.wasPressedThisFrame;
        }

        private static bool IsOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static bool IsCancelled(Pointer pointer)
        {
            return IsRightPressed(pointer) || IsInterrupted(pointer);
        }

        private static bool IsInterrupted(Pointer pointer)
        {
            return !pointer.added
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

        private enum PressKind
        {
            // Нажатия нет, оно началось над UI или прервано
            None,

            // Указатель с начала нажатия почти не сдвинулся
            Tap,
            Drag
        }
    }
}
