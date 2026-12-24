using System.Collections.Generic;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Узел скрипта: команда, условие или эвалуатор. Помнит параметры, которые в тексте явно не заданы (<c>[]</c>): по полю
    /// этого не узнать - у числа, enum и ссылки на секцию нет пустого значения, а null бывает и у ID, который не нашёл резолвер.
    /// </summary>
    public abstract class ScriptNode
    {
        // Имена полей: у шаблонов одного класса параметры разные, поле общее. null - таких параметров нет
        private List<string> m_UnsetParams;

        // Параметр этого узла не задан; вложенные узлы не проверяются
        public bool IsUnset(ScriptParam param)
        {
            return m_UnsetParams != null && m_UnsetParams.Contains(param.Name);
        }

        // Копия узла с теми же значениями параметров: вложенные узлы и блоки общие, отметки "не задан" свои
        public ScriptNode Clone()
        {
            var copy = (ScriptNode)MemberwiseClone();
            copy.m_UnsetParams = m_UnsetParams != null ? new List<string>(m_UnsetParams) : null;
            return copy;
        }

        // Значение параметра; снимает отметку "не задан"
        public void SetValue(ScriptParam param, object value)
        {
            param.Field.SetValue(this, value);
            m_UnsetParams?.Remove(param.Name);
        }

        public void MarkUnset(ScriptParam param)
        {
            m_UnsetParams ??= new List<string>();
            if (!m_UnsetParams.Contains(param.Name))
                m_UnsetParams.Add(param.Name);
        }
    }
}
