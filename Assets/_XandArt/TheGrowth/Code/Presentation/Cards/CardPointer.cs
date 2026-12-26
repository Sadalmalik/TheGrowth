using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Указатель (мышь или касание) над картами и объектами сцены. Стоит рядом с камерой локации; над UI сцену не трогает.
    /// Реагирует ближайшая под указателем карта или интерактивный объект (<see cref="PointerRaycaster"/>).
    /// <para>Мышь: наведение, нажатие берёт карту, отпускание кладёт, правая кнопка отменяет или открывает осмотр
    /// (<see cref="CardInspector"/>). Взятую карту ведёт только устройство, которым она взята; прерванный ввод (потеря фокуса,
    /// отключение устройства) и отпускание над UI возвращают карту.</para>
    /// <para>Касание: сдвиг пальца из любого места ведёт камеру, тап выделяет карту и ходит ею
    /// (<see cref="CardInteraction.Tap"/>), долгое касание открытой карты - осмотр. Жест ведёт первый палец, остальные не
    /// учитываются.</para>
    /// <para>Инвентарь (<see cref="InventoryHand"/>), мышь и касание одинаково: нажатие на место колоды разворачивает и
    /// сворачивает его, движение от карты ряда вбок листает, вверх - берёт карту; если листать нечего - берёт в любую сторону.
    /// Мышь листает и колесом.</para>
    /// <para>Клик по объекту сцены (<see cref="SceneObjectInteraction.Click"/>) и по карте столбца
    /// (<see cref="CardInteraction.Click"/>) - отпускание на той же цели без сдвига, у мыши и пальца одинаково. Время не
    /// ограничено, но долгое касание карты - осмотр. Тап по допустимой клетке выделенной карты - ход, а не клик по объекту за
    /// клеткой.</para>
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
        private SceneObjectInteraction m_Objects;

        [Inject]
        private GamepadCursor m_Cursor;

        [Inject]
        private InventoryHand m_Inventory;
#pragma warning restore CS0649

        private LocationCamera m_Camera;
        private PointerRaycaster m_Raycaster;

        // Устройство прошлого кадра, им начато нажатие
        private Pointer m_Pointer;

        // Устройство, которым взята карта; карту взял не этот класс - null
        private Pointer m_Holder;

        private PressKind m_Press;
        private Vector2 m_PressPosition;
        private Vector2 m_LastPosition;
        private Vector2 m_Delta;
        private float m_PressTime;

        // На чем начато нажатие; клики тогда не принимались - пусто
        private PointerTarget m_PressedTarget;

        public void OnLocationInit()
        {
            m_Camera = GetComponent<LocationCamera>();
            m_Raycaster = new PointerRaycaster();
        }

        public void OnLocationDispose()
        {
            m_Camera = null;
            m_Pointer = null;
            m_Holder = null;
            m_PressedTarget = default;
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
            m_Inventory.UpdateWidth();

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
                m_RowCard = null;
                m_IsScrolling = false;
                m_PressedTarget = default;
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
            m_Objects.Point(null);
            bool isDown = FindFirstTouch(screen) is { isInProgress: true };
            bool isLong = Time.unscaledTime - m_PressTime >= m_LongPressTime;
            var ray = GetRay(screen);
            var target = m_Press == PressKind.Tap ? FindTarget(ray) : default;
            UpdatePressedTarget(screen, target);
            bool isInventory = TickInventory(screen, target.Card, ray, isReleased: !isDown);
            if (!isInventory && m_Press == PressKind.Drag)
                m_Camera.Drag(m_LastPosition - m_Delta, m_LastPosition);
            else if (m_Press == PressKind.Tap && !isDown)
                TickTap(target, ray, isLong);
            else if (m_Press == PressKind.Tap && isLong)
                TryInspect(target.Card);

            if (!isDown)
                m_Press = PressKind.None;
        }

        // Допустимая клетка коллайдера не имеет: ход выделенной картой важнее объекта, который виден за клеткой
        private void TickTap(PointerTarget target, Ray ray, bool isLong)
        {
            // Долгое касание карты - осмотр, даже если он не открылся
            if (isLong && target.Card != null)
                return;

            bool isUsed = !isLong && m_Interaction.Tap(target.Card, ray);
            if (!isUsed)
                Click(target);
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
            bool isOverUI = IsOverUI();
            var ray = GetRay(pointer);
            var target = isOverUI ? default : FindTarget(ray);
            UpdatePressedTarget(pointer, target);

            // Пока листается ряд, клика по объекту не будет
            m_Objects.Point(m_RowCard == null ? target.Object : null);
            if (IsRightPressed(pointer) && TryInspect(target.Card))
                return;

            m_Interaction.Point(target.Card);
            var wheel = GetWheel(pointer);
            if (wheel != 0f && !isOverUI)
                m_Inventory.ScrollByWheel(wheel);

            // Что делать с картой ряда, решает направление движения
            bool isInventory = TickInventory(pointer, target.Card, ray, pointer.press.wasReleasedThisFrame);
            if (isInventory || m_Inventory.Contains(target.Card))
                return;

            if (pointer.press.wasPressedThisFrame && m_Interaction.TryTake(target.Card))
                m_Holder = pointer;
            else if (pointer.press.wasReleasedThisFrame && m_Press == PressKind.Tap)
                Click(target);
        }

        private void UpdatePressedTarget(Pointer pointer, PointerTarget target)
        {
            if (pointer.press.wasPressedThisFrame)
                m_PressedTarget = m_Objects.IsActive ? target : default;
        }

        // Отпускание на другой цели - не клик
        private void Click(PointerTarget target)
        {
            if (!target.Equals(m_PressedTarget))
                return;

            if (target.Object != null)
                m_Objects.Click(target.Object);
            else
                m_Interaction.Click(target.Card);
        }

        private static float GetWheel(Pointer pointer)
        {
            return pointer is Mouse mouse ? mouse.scroll.ReadValue().y : 0f;
        }

        // Стоящий указатель выбору с геймпада не мешает
        private bool IsUsed(Pointer pointer)
        {
            return m_Delta != Vector2.zero
                || pointer.press.isPressed
                || IsRightPressed(pointer)
                || GetWheel(pointer) != 0f;
        }

        private void TickHeld()
        {
            bool isReleased = m_Holder is Touchscreen screen
                ? FindFirstTouch(screen) is not { isInProgress: true }
                : !m_Holder.press.isPressed;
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
            m_RowCard = null;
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
            return GetRay(pointer.position.ReadValue());
        }

        private Ray GetRay(Vector2 position)
        {
            return m_Camera.Camera.ScreenPointToRay(position);
        }

        // Место колоды коллайдера не имеет и бывает пустым: объект за ним не виден
        private PointerTarget FindTarget(Ray ray)
        {
            var target = m_Raycaster.Find(ray, m_Camera.Camera.farClipPlane);
            return target.Object != null && m_Inventory.IsDeck(ray) ? default : target;
        }

#region Inventory

        // Карта ряда инвентаря, с которой начато нажатие; null - нажатие не на ряду или уже отработано
        private Entity m_RowCard;

        // Направление выбрано: нажатие листает ряд
        private bool m_IsScrolling;

        // true - нажатие занято инвентарем
        private bool TickInventory(Pointer pointer, Entity card, Ray ray, bool isReleased)
        {
            if (pointer.press.wasPressedThisFrame && m_Press == PressKind.Tap && m_Inventory.Contains(card))
                m_RowCard = card;

            if (m_Press == PressKind.Tap && isReleased && m_Inventory.IsDeck(ray))
            {
                m_Press = PressKind.None;
                m_Inventory.Toggle();
                return true;
            }

            if (m_RowCard == null || m_Press != PressKind.Drag)
                return false;

            // Отпускание мог обработать другой режим: осмотр или карта, взятая геймпадом
            if (isReleased || !pointer.press.isPressed)
                m_RowCard = null;
            else if (m_IsScrolling)
                m_Inventory.Drag(GetRay(m_LastPosition - m_Delta), ray);
            else
                StartRowDrag(pointer, ray);

            return true;
        }

        private void StartRowDrag(Pointer pointer, Ray ray)
        {
            var move = m_LastPosition - m_PressPosition;
            bool isTaking = move.y > Mathf.Abs(move.x) || !m_Inventory.CanScroll;
            if (isTaking && m_Interaction.TryTake(m_RowCard))
            {
                m_Holder = pointer;
                m_RowCard = null;

                // Указатель уже мог уйти с ряда на объект
                m_Objects.Point(null);
                return;
            }

            // Взять карту сейчас нельзя - нажатие все равно остается за рядом
            m_IsScrolling = true;
            m_Inventory.Drag(GetRay(m_PressPosition), ray);
        }

#endregion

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
