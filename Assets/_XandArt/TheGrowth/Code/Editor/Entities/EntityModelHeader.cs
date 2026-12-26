using System.Collections.Generic;
using System.Linq;
using TheGrowth.EditorTools.Content;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    // Шапка инспектора модели: число ошибок конфига и тексты ошибок, у которых нет своего поля. Ошибок нет - скрыта
    internal sealed class EntityModelHeader : VisualElement
    {
        private readonly Label m_Count = new Label();
        private readonly Label m_Errors = new Label();

        // Ошибок нет - пусто
        public string CountText => m_Count.text;

        // Ошибки без поля; нет - пусто
        public string ErrorText => m_Errors.text;

        public EntityModelHeader()
        {
            AddToClassList("entity-model__header");
            m_Count.AddToClassList("entity-model__error-count");
            Add(m_Count);
            m_Errors.AddToClassList("entity-model__error");
            Add(m_Errors);
        }

        /// <param name="count">Все ошибки, вместе с показанными у полей.</param>
        /// <param name="errors">Не показанные у полей.</param>
        public void Show(int count, List<ConfigProblem> errors)
        {
            var noun = count == 1 ? "error" : "errors";
            m_Count.text = count == 0 ? string.Empty : $"● {count} {noun}";
            m_Errors.text = string.Join("\n", errors.Select(error => error.Message));
            m_Errors.EnableInClassList("growth-hidden", errors.Count == 0);
            EnableInClassList("growth-hidden", count == 0);
        }
    }
}
