using System.Collections.Generic;
using System.Linq;
using TheGrowth.Architecture.IOC;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Геймпад над картами и объектами сцены: левый стик или крестовина выбирает карту, которую можно взять, или интерактивный
    /// объект области, A берёт и кладёт карту или кликает по объекту и карте столбца, правый стик ведёт взятую карту,
    /// B возвращает её, Y - осмотр (правый стик вращает), X пропускает ход; View - развернуть и свернуть инвентарь, выбор
    /// карты в нём прокручивает ряд. Стоит рядом с камерой локации.
    /// Включается сам, когда геймпад использован, и уступает указателю, когда тот сдвинут (<see cref="GamepadCursor"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LocationCamera))]
    public sealed class CardGamepad : MonoBehaviour, ILocationBehaviour
    {
        // Отклонение стика, которое считается шагом выбора
        private const float StepThreshold = 0.5f;

        // Косинус половины угла, в котором ищется следующая цель
        private const float StepCone = 0.5f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds between selection steps while the stick is held")]
        private float m_StepInterval = 0.3f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Speed of the held card in screen heights per second")]
        private float m_LeadSpeed = 0.9f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Speed of the inspected card, the same as a pointer moving this many screen heights per second")]
        private float m_RotationSpeed = 0.7f;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private CardInteraction m_Interaction;

        [Inject]
        private CardInspector m_Inspector;

        [Inject]
        private SceneObjectInteraction m_Objects;

        [Inject]
        private SlotPresenter m_Presenter;

        [Inject]
        private GamepadCursor m_Cursor;

        [Inject]
        private InventoryHand m_Inventory;

        [Inject]
        private LocationRoot m_Root;
#pragma warning restore CS0649

        // Что можно выбрать и точки на экране
        private readonly List<PointerTarget> m_Targets = new List<PointerTarget>();
        private readonly List<Vector2> m_Points = new List<Vector2>();
        private LocationCamera m_Camera;
        private PointerTarget m_Selected;

        // Геймпад, которым взята карта; карту взял не этот класс - null
        private Gamepad m_Holder;

        private float m_NextStepTime;
        private bool m_WasActive;

        private Vector2 CursorPosition => m_Cursor.Position.GetValueOrDefault();

        // Выбранное сейчас можно взять или нажать
        private bool HasTarget => m_Interaction.Hovered != null || m_Objects.Hovered != null;

        public void OnLocationInit()
        {
            m_Camera = GetComponent<LocationCamera>();
        }

        public void OnLocationDispose()
        {
            m_Camera = null;
            m_Selected = default;
            m_Targets.Clear();
            m_Holder = null;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                CancelHeld();
        }

        private void Update()
        {
            if (m_Camera == null)
                return;

            // Нажатие, которым закрыто окно UI, поля не касается
            bool wasActive = m_WasActive;
            m_WasActive = m_Objects.IsActive;

            // Взятую карту вернули модель, блокировка ввода или указатель
            if (m_Interaction.Held == null)
                m_Holder = null;

            var gamepad = m_Holder ?? Gamepad.current;
            if (gamepad == null)
                return;

            if (m_Holder is { added: false })
                CancelHeld();
            else if (m_Inspector.IsOpen)
                TickInspect(gamepad);
            else if (m_Holder != null)
                TickHeld(gamepad);
            else if (m_Interaction.Held == null)
                TickFree(gamepad, wasActive && m_WasActive);
        }

        private void CancelHeld()
        {
            if (m_Holder == null)
                return;

            m_Holder = null;
            m_Interaction.Cancel();
        }

        private void TickInspect(Gamepad gamepad)
        {
            if (gamepad.buttonNorth.wasPressedThisFrame)
                m_Inspector.Close();
            else
                m_Inspector.Rotate(gamepad.rightStick.ReadValue() * (m_RotationSpeed * Time.unscaledDeltaTime));
        }

        private void TickHeld(Gamepad gamepad)
        {
            if (gamepad.buttonEast.wasPressedThisFrame)
            {
                CancelHeld();
                return;
            }

            m_Cursor.IsFollowed = true;
            var offset = gamepad.rightStick.ReadValue() * (m_LeadSpeed * Screen.height * Time.deltaTime);
            m_Cursor.MoveTo(CursorPosition + offset);
            var ray = m_Camera.Camera.ScreenPointToRay(CursorPosition);
            if (gamepad.buttonSouth.wasPressedThisFrame)
                m_Interaction.Drop(ray);
            else
                m_Interaction.Update(ray, Time.deltaTime);

            if (m_Interaction.Held == null)
                m_Holder = null;
        }

        private void TickFree(Gamepad gamepad, bool canAct)
        {
            bool isActing = gamepad.buttonSouth.wasPressedThisFrame;
            bool isInspecting = gamepad.buttonNorth.wasPressedThisFrame;
            var step = ReadStep(gamepad);
            bool hasInput = isActing || isInspecting || step != Vector2.zero;
            if (canAct && gamepad.buttonWest.wasPressedThisFrame)
            {
                m_Interaction.SkipTurn();
                return;
            }

            if (gamepad.selectButton.wasPressedThisFrame && m_Inventory.IsAvailable)
            {
                m_Inventory.Toggle();
                SelectVisible();
            }
            else if (IsRowStep(step))
            {
                var next = m_Inventory.SelectNext(m_Selected.Card, (int)Mathf.Sign(step.x));
                if (next != null)
                    m_Selected = new PointerTarget(next);
            }
            else if (canAct && hasInput)
            {
                // Без выбранной цели первое нажатие только выбирает
                if (m_Cursor.Position == null || !HasTarget)
                    SelectFirst();
                else if (isActing)
                    Act(gamepad);
                else if (isInspecting)
                    m_Inspector.TryOpen(m_Selected.Card, m_Camera.Camera);
                else if (step != Vector2.zero)
                    SelectNext(step);
            }

            // Клик мог начать экспедицию: локация уже закрыта
            if (m_Camera == null
                || m_Cursor.Position == null
                || m_Holder != null
                || m_Inspector.IsOpen)
                return;

            m_Interaction.Point(m_Selected.Card);
            m_Objects.Point(m_Selected.Object);

            // Сыгранная карта уезжает с поля - камера за ней не идет; ряд инвентаря движется вместе с камерой
            m_Cursor.IsFollowed = HasTarget && !m_Inventory.Contains(m_Selected.Card);
            if (HasTarget && TryGetScreenPoint(m_Selected, out Vector2 point))
                m_Cursor.MoveTo(point);
        }

        private void Act(Gamepad gamepad)
        {
            if (m_Selected.Object != null)
                m_Objects.Click(m_Selected.Object);
            else if (m_Interaction.TryTake(m_Selected.Card))
                m_Holder = gamepad;
            else
                m_Interaction.Click(m_Selected.Card);
        }

        // Карта, выбранная в развернутом ряду: она может быть и за краем экрана
        private bool IsRowStep(Vector2 step)
        {
            return m_Cursor.Position != null
                && Mathf.Abs(step.x) > Mathf.Abs(step.y)
                && m_Inventory.Contains(m_Selected.Card);
        }

        // Первая карта развернутого ряда
        private void SelectVisible()
        {
            var card = m_Inventory.VisibleCards.FirstOrDefault();
            if (card == null)
                return;

            m_Selected = new PointerTarget(card);
            if (TryGetScreenPoint(m_Selected, out Vector2 point))
                m_Cursor.MoveTo(point);
        }

        // Направление шага; удерживаемый стик повторяет шаг через интервал
        private Vector2 ReadStep(Gamepad gamepad)
        {
            var direction = gamepad.leftStick.ReadValue();
            if (direction.magnitude < StepThreshold)
                direction = gamepad.dpad.ReadValue();

            if (direction.magnitude < StepThreshold)
            {
                m_NextStepTime = 0f;
                return Vector2.zero;
            }

            if (Time.unscaledTime < m_NextStepTime)
                return Vector2.zero;

            m_NextStepTime = Time.unscaledTime + m_StepInterval;
            return direction.normalized;
        }

        // Прежняя цель, если она еще доступна, иначе ближайшая
        private void SelectFirst()
        {
            FindTargets();
            var index = m_Targets.IndexOf(m_Selected);
            if (index < 0)
            {
                var center = new Vector2(Screen.width, Screen.height) * 0.5f;
                index = FindNearest(m_Points, m_Cursor.Position ?? center);
            }

            Select(index);
        }

        private void SelectNext(Vector2 direction)
        {
            FindTargets();
            Select(FindNext(m_Points, CursorPosition, direction));
        }

        private void Select(int index)
        {
            if (index < 0)
                return;

            m_Selected = m_Targets[index];
            m_Cursor.MoveTo(m_Points[index]);
        }

        private void FindTargets()
        {
            m_Targets.Clear();
            m_Points.Clear();
            foreach (var card in m_Interaction.GetTakeableCards().Concat(m_Interaction.GetClickableCards()))
                AddTarget(new PointerTarget(card));

            // Объект за краем экрана - тоже: камера доедет до него, если его видно из области
            foreach (var target in m_Root.Behaviours.OfType<IPointerObject>())
            {
                if (target.IsInteractive && target.TryGetBounds(out Bounds bounds) && m_Camera.CanSee(bounds))
                    AddTarget(new PointerTarget(target));
            }
        }

        private void AddTarget(PointerTarget target)
        {
            if (!TryGetScreenPoint(target, out Vector2 point))
                return;

            m_Targets.Add(target);
            m_Points.Add(point);
        }

        // Точка может быть за краем экрана: объект виден частично или до него надо доехать
        private bool TryGetScreenPoint(PointerTarget target, out Vector2 point)
        {
            point = default;
            if (!TryGetPosition(target, out Vector3 position))
                return false;

            var screenPoint = m_Camera.Camera.WorldToScreenPoint(position);
            point = screenPoint;
            return screenPoint.z > 0f;
        }

        private bool TryGetPosition(PointerTarget target, out Vector3 position)
        {
            position = default;
            if (target.Object != null)
            {
                if (!target.Object.TryGetBounds(out Bounds bounds))
                    return false;

                position = bounds.center;
                return true;
            }

            var view = m_Presenter.FindCard(target.Card);
            if (view == null)
                return false;

            position = view.transform.position;
            return true;
        }

        private static int FindNearest(IReadOnlyList<Vector2> points, Vector2 from)
        {
            var found = -1;
            var min = float.MaxValue;
            for (var i = 0; i < points.Count; i++)
            {
                var distance = Vector2.Distance(points[i], from);
                if (distance >= min)
                    continue;

                found = i;
                min = distance;
            }

            return found;
        }

        // Ближайшая точка в направлении шага; отклонение в сторону считается вдвойне; -1 - в этом направлении точек нет
        internal static int FindNext(IReadOnlyList<Vector2> points, Vector2 from, Vector2 direction)
        {
            var found = -1;
            var min = float.MaxValue;
            for (var i = 0; i < points.Count; i++)
            {
                var offset = points[i] - from;
                var along = Vector2.Dot(offset, direction);
                if (along <= offset.magnitude * StepCone)
                    continue;

                var score = along + 2f * (offset - direction * along).magnitude;
                if (score >= min)
                    continue;

                found = i;
                min = score;
            }

            return found;
        }
    }
}
