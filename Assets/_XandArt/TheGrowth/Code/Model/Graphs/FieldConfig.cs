using System;
using TheGrowth.Core.Content;
using UnityEngine;

namespace TheGrowth.Model.Graphs
{
    /// <summary>
    /// Настройки поля, общие для проекта: размер карты в 3D (<see cref="CardSize"/>: x - ширина вдоль оси X графа, y - длина
    /// вдоль Z, в локальных единицах графа) и шаг новых сеток (<see cref="GridStep"/>, множитель размера карты). По размеру
    /// карты редактор поля рисует слоты прямоугольниками, считает автоконнект и минимальный радиус; размер клетки сетки -
    /// <see cref="CellSize"/>. Поставленные сетки хранят свой шаг (<see cref="GraphGrid.Step"/>) и от настройки не меняются.
    /// В проекте ровно один (проверяет валидатор контента), лежит в <c>Content/Field/</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Field Config", fileName = "FieldConfig")]
    public sealed class FieldConfig : ContentAsset
    {
        public const float MinCardSide = 0.01f;
        public const float MinGridStep = 0.01f;

        // Зазор между картами - 0,4 размера карты
        public const float DefaultGridStep = 1.4f;

        // Размер карты по умолчанию (как в прототипе): ширина 1,5, длина 2
        public static readonly Vector2 DefaultCardSize = new Vector2(1.5f, 2f);

        [SerializeField]
        [Min(MinCardSide)]
        [Tooltip("Card size on the field: x - width along the X axis of the graph, y - length along its Z axis.")]
        private Vector2 m_CardSize = DefaultCardSize;

        [SerializeField]
        [Min(MinGridStep)]
        [Tooltip("Step of new grids and cell size of shapes in card sizes, 1 - edge to edge; redraw placed grids after edits.")]
        private float m_GridStep = DefaultGridStep;

        // X - ширина карты (вдоль оси X графа), Y - длина (вдоль оси Z); стороны не меньше MinCardSide
        public Vector2 CardSize
            => new Vector2(Mathf.Max(MinCardSide, m_CardSize.x), Mathf.Max(MinCardSide, m_CardSize.y));

        // Шаг новых сеток в размерах карты: 1 - карты встык
        public float GridStep => Mathf.Max(MinGridStep, m_GridStep);

        // Размер клетки сетки в локальных единицах графа: X - шаг вдоль оси X, Y - вдоль оси Z
        public Vector2 CellSize => Metrics.CellSize;

        public FieldMetrics Metrics => FieldMetrics.FromStep(CardSize, GridStep);

        public static Vector2 GetCardSize(IContentRegistry content)
        {
            return GetMetrics(content).CardSize;
        }

        // Размеры из первого конфига реестра; конфига нет - FieldMetrics.Default (ошибку показывает валидатор)
        public static FieldMetrics GetMetrics(IContentRegistry content)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));

            var configs = content.GetAll<FieldConfig>();
            return configs.Count > 0 && configs[0] != null ? configs[0].Metrics : FieldMetrics.Default;
        }

        // Только тесты
        internal void SetCardSize(Vector2 size)
        {
            m_CardSize = size;
        }

        // Только тесты
        internal void SetGridStep(float step)
        {
            m_GridStep = step;
        }
    }
}
