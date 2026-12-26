using System;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    public sealed class PropertyTableColumn
    {
        /// <param name="title">Заголовок; null - без него (заголовков нет ни у одной колонки - строки заголовков нет).</param>
        /// <param name="width">Ширина; 0 - все свободное место.</param>
        /// <param name="createCell">
        /// Ячейка по элементу массива. Поля <c>PropertyField</c> привязывает таблица; свой элемент сам следит за изменениями
        /// (<c>TrackPropertyValue</c>).
        /// </param>
        public PropertyTableColumn(string title, float width, Func<SerializedProperty, VisualElement> createCell)
        {
            Title = title;
            Width = width;
            CreateCell = createCell;
        }

        public string Title { get; }

        public float Width { get; }

        public Func<SerializedProperty, VisualElement> CreateCell { get; }

        // Класс стиля заголовка и ячеек (выравнивание); null - без него
        public string ClassName { get; set; }

        // Ошибка ячейки (элемент массива, индекс строки); null - ошибки нет. Проверяется после каждого изменения объекта
        public Func<SerializedProperty, int, string> GetError { get; set; }
    }
}
