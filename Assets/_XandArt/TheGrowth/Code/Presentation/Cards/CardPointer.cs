using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Locations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Указатель (мышь или касание) над картами. Стоит рядом с камерой локации; над UI карт и камеры не трогает.
    /// <para>Мышь: наведение, нажатие берёт карту, отпускание кладёт, правая кнопка отменяет или открывает осмотр
    /// (<see cref="CardInspector"/>). Взятую карту ведёт только устройство, которым она взята; прерванный ввод (потеря фокуса,
    /// отключение устройства) и отпускание над UI возвращают карту.</para>
    /// <para>Касание: сдвиг пальца из любого места ведёт камеру, тап выделяет карту и ходит ею
    /// (<see cref="CardInteraction.Tap"/>), долгое касание открытой карты - осмотр. Жест ведёт первый палец, остальные не
    /// учитываются.</para>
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

        private LocationCamera m_Camera;

        // Устройство прошлого кадра, им начато нажатие
        private Pointer m_Pointer;

        // Устройство, которым взята карта; карту взял не этот класс - null
        private Pointer m_Holder;

        private PressKind m_Press;
        private Vector2 m_PressPosition;
        private Vector2 m_LastPosition;
        private Vector2 m_Delta;
        private float m_PressTime;

        public void OnLocationInit()
        {
            m_Camera = GetComponent<LocationCamera>();
        }

        public void OnLocationDispose()
        {
            m_Camera = null;
            m_Pointer = null;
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

        // Игрок ушел в другую область: после возврата это не то же нажатие, а прежняя точка указателя устарела
        private void OnDisable()
        {
            m_Press = PressKind.None;
            m_Pointer = null;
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

            m_Interaction.CheckSelection();

            // Взятую карту вернули модель или блокировка ввода
            if (m_Interaction.Held == null)
                m_Holder = null;

            var pointer = m_Holder ?? Pointer.current;
            TickPress(pointer);
            if (m_Inspector.IsOpen)
                TickInspect(pointer);
            else if (m_Holder != null)
                TickHeld();
            else if (m_Interaction.Held != null)
                TickHeldByGamepad(pointer);
            else if (pointer is Touchscreen screen)
                TickTouch(screen);
            else
                TickFree(pointer);
        }

        private void TickPress(Pointer pointer)
        {
            // Нажатие продолжает только устройство, которым оно начато
            bool isNew = pointer != m_Pointer;
            if (isNew)
                m_Press = PressKind.None;

            m_Pointer = pointer;
            if (pointer == null || IsInterrupted(pointer))
            {
                m_Press = PressKind.None;
                return;
            }

            var position = pointer.position.ReadValue();
            m_Delta = isNew || pointer.press.wasPressedThisFrame ? Vector2.zero : position - m_LastPosition;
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
            {
                // Отпускание закрыло осмотр - для поля это не тап
                m_Press = PressKind.None;
                m_Inspector.Close();
            }
            else if (m_Press == PressKind.Drag && pointer.press.isPressed)
            {
                m_Inspector.Rotate(m_Delta / Screen.height);
            }
        }

        // Нажатие возвращает карту, дальше управляет указатель
        private void TickHeldByGamepad(Pointer pointer)
        {
            if (pointer == null || !pointer.press.wasPressedThisFrame && !IsRightPressed(pointer))
                return;

            m_Interaction.Cancel();

            // Отпускание этого нажатия - не тап, а сдвинуть камеру палец может сразу
            if (m_Press == PressKind.Tap)
                m_Press = PressKind.Drag;
        }

        // Наведения у касания нет
        private void TickTouch(Touchscreen screen)
        {
            if (m_Press == PressKind.None && !screen.press.isPressed)
                return;

            m_Cursor.Clear();
            m_Interaction.ClearHovered();
            bool isDown = FindFirstTouch(screen) is { isInProgress: true };
            bool isLong = Time.unscaledTime - m_PressTime >= m_LongPressTime;
            var ray = GetRay(screen);
            if (m_Press == PressKind.Drag)
                m_Camera.Drag(m_LastPosition - m_Delta, m_LastPosition);
            else if (m_Press == PressKind.Tap && !isDown && !isLong)
                m_Interaction.Tap(FindCard(ray), ray);
            else if (m_Press == PressKind.Tap && isDown && isLong)
                TryInspect(FindCard(ray));

            if (!isDown)
                m_Press = PressKind.None;
        }

        // Касание, которым начат жест; null - его место заняло новое. primaryTouch длится, пока не подняты все пальцы
        private static TouchControl FindFirstTouch(Touchscreen screen)
        {
            var id = screen.primaryTouch.touchId.ReadValue();
            foreach (var touch in screen.touches)
            {
                if (touch.touchId.ReadValue() == id)
                    return touch;
            }

            return null;
        }

        private void TickFree(Pointer pointer)
        {
            if (pointer == null || m_Cursor.Position != null && !IsUsed(pointer))
                return;

            m_Cursor.Clear();
            var card = IsOverUI() ? null : FindCard(GetRay(pointer));
            if (IsRightPressed(pointer) && TryInspect(card))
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
            else
                m_Interaction.Update(GetRay(m_Holder), Time.deltaTime);
        }

        private bool TryInspect(Entity card)
        {
            if (!m_Inspector.TryOpen(card, m_Camera.Camera))
                return false;

            // Отпускание этого нажатия осмотр не закрывает, а палец может сразу вращать карту
            m_Press = PressKind.Drag;
            return true;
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
                || pointer is Touchscreen screen
                && FindFirstTouch(screen) is { } touch
                && touch.phase.ReadValue() == TouchPhase.Canceled;
        }

        private Ray GetRay(Pointer pointer)
        {
            return m_Camera.Camera.ScreenPointToRay(pointer.position.ReadValue());
        }

        private static Entity FindCard(Ray ray)
        {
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
