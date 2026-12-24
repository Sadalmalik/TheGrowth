using System;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Пункт всплывающего списка (<see cref="SearchPopup"/>): имя и данные вызывающего; остальное необязательно. Поиск - по
    /// имени и описанию.
    /// </summary>
    public sealed class SearchPopupItem
    {
        public SearchPopupItem(string name, object value = null)
        {
            Name = name ?? string.Empty;
            Value = value;
        }

        public string Name { get; }

        public object Value { get; }

        // Заголовок группы; пункты одной группы показываются вместе, группы - в порядке появления
        public string Group { get; set; }

        // Подпись справа: тип, ключ, количество
        public string Note { get; set; }

        // Показывается внизу списка, пока пункт выделен
        public string Description { get; set; }

        // Причина, по которой пункт нельзя выбрать (вместо Note); null - можно
        public string DisabledReason { get; set; }

        // Стоит сейчас: отмечен галочкой, список открывается на нем
        public bool IsCurrent { get; set; }

        // Вид пункта вместо имени: чип, шаблон с цветами; null - имя
        public Func<VisualElement> CreateContent { get; set; }

        public bool IsEnabled => DisabledReason == null;
    }
}
