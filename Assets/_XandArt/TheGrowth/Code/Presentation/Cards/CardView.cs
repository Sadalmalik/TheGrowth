using System;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Entities;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Вьюха карты - одна для всех мест. Карта лежит в плоскости XZ лицом вверх (+Y), верх картинки - к +Z. Узлы вложены и
    /// анимируются независимо: корень - перемещение, <see cref="Reaction"/> - реакции на месте, <see cref="Tilt"/> - наклон,
    /// <see cref="Flip"/> - переворот. Вид - компонент <see cref="CardVisual"/>; без него - заглушка с ID. Привязывает и
    /// отвязывает <see cref="CardViewPool"/>. В своём префабе карты (<see cref="CardVisualSettings.Prefab"/>) слои и тексты
    /// могут быть не заданы.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class CardView : MonoBehaviour
    {
        // Вокруг длинной оси карты
        private const float FaceDownAngle = 180f;

        [Header("Nodes")]
        [SerializeField]
        private Transform m_Reaction;

        [SerializeField]
        private Transform m_Tilt;

        [SerializeField]
        private Transform m_Flip;

        [Header("Face")]
        [SerializeField]
        private SpriteRenderer m_Background;

        [SerializeField]
        private SpriteRenderer m_Picture;

        [SerializeField]
        private SpriteRenderer m_Frame;

        [SerializeField]
        private TMP_Text m_Number;

        [SerializeField]
        [Tooltip("Text of a card without the visual component: its id.")]
        private TMP_Text m_Stub;

        private VariableDeclaration m_NumberVariable;
        private CardBrain m_Brain;

        public Transform Reaction => m_Reaction;
        public Transform Tilt => m_Tilt;
        public Transform Flip => m_Flip;
        public bool HasNodes => m_Reaction != null && m_Tilt != null && m_Flip != null;

        // Показываемая карта; вьюха свободна - null
        public Entity Entity { get; private set; }

        internal void Bind(Entity entity, CardViewConfig config, VariableCatalog variables)
        {
            if (Entity != null)
                throw new InvalidOperationException($"{name} already shows {Entity}");

            Entity = entity ?? throw new ArgumentNullException(nameof(entity));
            var visual = entity.Get<CardVisual>()?.Settings;
            var background = visual?.Background;
            SetSprite(m_Background, background != null ? background : config.DefaultBackground);
            SetSprite(m_Picture, visual?.Picture);
            SetSprite(m_Frame, visual?.Frame);
            SetText(m_Stub, visual == null ? entity.Model.Id : null);

            m_NumberVariable = FindNumberVariable(entity, visual, variables);
            UpdateNumber();
            entity.Variables.Changed += HandleVariableChanged;

            m_Brain = entity.Get<CardBrain>();
            if (m_Brain != null)
                m_Brain.FaceChanged += HandleFaceChanged;

            SetFaceUp(m_Brain?.IsFaceUp ?? true);
        }

        private void HandleFaceChanged(CardBrain brain)
        {
            SetFaceUp(brain.IsFaceUp);
        }

        private void HandleVariableChanged(VariableChanged change)
        {
            if (change.Declaration == m_NumberVariable)
                UpdateNumber();
        }

        private void UpdateNumber()
        {
            SetText(m_Number, m_NumberVariable != null ? Entity.Variables.Get(m_NumberVariable).ToString() : null);
        }

        // null - у карты нет такой переменной, ошибку показывает валидатор контента
        private static VariableDeclaration FindNumberVariable(
            Entity entity,
            CardVisualSettings visual,
            VariableCatalog variables)
        {
            return !string.IsNullOrEmpty(visual?.NumberVariable)
                && variables.TryGet(visual.NumberVariable, out VariableDeclaration variable)
                && variable.Scope == VariableScope.Card
                && entity.Variables.Contains(variable)
                    ? variable
                    : null;
        }

        private static void SetSprite(SpriteRenderer layer, Sprite sprite)
        {
            if (layer == null)
                return;

            layer.sprite = sprite;
            layer.enabled = sprite != null;
        }

        private static void SetText(TMP_Text label, string text)
        {
            if (label == null)
                return;

            label.text = text;
            label.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        internal void Unbind()
        {
            if (Entity == null)
                return;

            Entity.Variables.Changed -= HandleVariableChanged;
            if (m_Brain != null)
                m_Brain.FaceChanged -= HandleFaceChanged;

            m_Brain = null;
            Entity = null;
            m_NumberVariable = null;
            ResetNode(transform);
            ResetNode(m_Reaction);
            ResetNode(m_Tilt);
            ResetNode(m_Flip);
        }

        private static void ResetNode(Transform node)
        {
            node.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            node.localScale = Vector3.one;
        }

        // Без анимации
        public void SetFaceUp(bool isFaceUp)
        {
            m_Flip.localRotation = GetFlipRotation(isFaceUp);
        }

        public static Quaternion GetFlipRotation(bool isFaceUp)
        {
            return Quaternion.Euler(0f, 0f, isFaceUp ? 0f : FaceDownAngle);
        }

        // Порядок рисования карты целиком; 0 - по расстоянию до камеры
        public void SetSortingOrder(int order)
        {
            GetComponent<SortingGroup>().sortingOrder = order;
        }
    }
}
