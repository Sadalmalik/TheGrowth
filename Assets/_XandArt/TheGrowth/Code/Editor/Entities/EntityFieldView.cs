using System.Collections.Generic;
using System.Linq;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Поле инспектора модели с местом под ошибку: красная подпись и рамка, текст ошибки - под полем. Показывает ошибки своего
    /// поля и вложенных в него.
    /// </summary>
    internal sealed class EntityFieldView : VisualElement
    {
        private readonly string m_Path;
        private readonly Label m_Error = new Label();

        // null - ошибок нет
        public string Error { get; private set; }

        /// <param name="path">Путь сериализованного поля (<see cref="EntityModelFields"/>).</param>
        /// <param name="content">Само поле; null - только текст ошибки.</param>
        /// <param name="isErrorInContent">Ошибку показывает само поле (теги, переменные): под полем текста нет.</param>
        public EntityFieldView(string path, VisualElement content = null, bool isErrorInContent = false)
        {
            m_Path = path;
            name = path;
            AddToClassList("entity-model__field");
            if (content != null)
                Add(content);

            m_Error.AddToClassList("entity-model__error");
            if (!isErrorInContent)
                Add(m_Error);

            ShowErrors(new List<ConfigProblem>());
        }

        // Показать ошибки поля; возвращает остальные
        public List<ConfigProblem> ShowErrors(List<ConfigProblem> errors)
        {
            var own = errors.Where(error => error.IsAt(m_Path)).Select(error => error.Message).ToList();
            Error = own.Count > 0 ? string.Join("\n", own) : null;
            m_Error.text = Error;
            m_Error.EnableInClassList("growth-hidden", Error == null);
            EnableInClassList(EditorControlTool.ErrorClass, Error != null && m_Error.parent != null);
            return errors.Where(error => !error.IsAt(m_Path)).ToList();
        }
    }
}
