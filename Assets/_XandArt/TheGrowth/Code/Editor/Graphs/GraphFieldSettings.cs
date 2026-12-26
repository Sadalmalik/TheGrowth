using System;
using TheGrowth.Core.Content;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model.Graphs;
using UnityEditor;
using UnityEngine;

namespace TheGrowth.EditorTools.Graphs
{
    /// <summary>
    /// Размер карты и шаг новых сеток для редактора поля: <see cref="FieldConfig"/> из реестра контента проекта; реестра или
    /// конфига нет - значения по умолчанию (<see cref="FieldConfig.DefaultCardSize"/>, <see cref="FieldConfig.DefaultGridStep"/>;
    /// отсутствие конфига - ошибка валидатора контента). Тесты подменяют значения на время (<see cref="Override"/>).
    /// Найденный конфиг запоминается (гизмо читает размер каждый кадр), удалённый ищется заново.
    /// </summary>
    public static class GraphFieldSettings
    {
        private static OverrideValues? m_Override;
        private static FieldConfig m_Config;

        // X - ширина карты (вдоль оси X графа), Y - длина (вдоль оси Z)
        public static Vector2 CardSize => m_Override?.CardSize ?? LoadCardSize();

        // Шаг новых сеток в размерах карты
        public static float GridStep => m_Override?.GridStep ?? LoadGridStep();

        // Размер клетки новой сетки в локальных единицах графа: X - вдоль оси X, Y - вдоль оси Z
        public static Vector2 CellSize => Metrics.CellSize;

        public static FieldMetrics Metrics => FieldMetrics.FromStep(CardSize, GridStep);

        // Конфиг настроек поля из реестра контента проекта или null
        public static FieldConfig FindConfig()
        {
            if (m_Config != null)
                return m_Config;

            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            if (registry == null)
                return null;

            var configs = registry.GetAll<FieldConfig>();
            m_Config = configs.Count > 0 ? configs[0] : null;
            return m_Config;
        }

        // Подменить размер карты и шаг сеток до IDisposable.Dispose (тесты); прежняя подмена восстанавливается
        internal static IDisposable Override(Vector2 cardSize, float gridStep)
        {
            var scope = new OverrideScope(m_Override);
            m_Override = new OverrideValues { CardSize = cardSize, GridStep = gridStep };
            return scope;
        }

        private static Vector2 LoadCardSize()
        {
            var config = FindConfig();
            return config != null ? config.CardSize : FieldConfig.DefaultCardSize;
        }

        private static float LoadGridStep()
        {
            var config = FindConfig();
            return config != null ? config.GridStep : FieldConfig.DefaultGridStep;
        }

        private struct OverrideValues
        {
            public Vector2 CardSize;
            public float GridStep;
        }

        private sealed class OverrideScope : IDisposable
        {
            private readonly OverrideValues? m_Previous;
            private bool m_IsDisposed;

            public OverrideScope(OverrideValues? previous)
            {
                m_Previous = previous;
            }

            public void Dispose()
            {
                if (m_IsDisposed)
                    return;

                m_IsDisposed = true;
                m_Override = m_Previous;
            }
        }
    }
}
