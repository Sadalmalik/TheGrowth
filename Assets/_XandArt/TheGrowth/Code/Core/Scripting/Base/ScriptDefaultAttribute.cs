using System;

namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Значение параметра у нового узла (<see cref="ScriptTemplate.CreateNode"/>): литерал типа поля или результата эвалуатора
    /// (<c>1f</c> у <c>Evaluator&lt;float&gt;</c>). Без атрибута параметр нового узла не задан. На разбор текста не влияет.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false, AllowMultiple = false)]
    public sealed class ScriptDefaultAttribute : Attribute
    {
        public object Value { get; }

        public ScriptDefaultAttribute(object value)
        {
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }
    }
}
