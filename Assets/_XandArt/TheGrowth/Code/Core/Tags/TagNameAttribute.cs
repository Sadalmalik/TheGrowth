using System;
using UnityEngine;

namespace TheGrowth.Core.Tags
{
    /// <summary>
    /// Поле с именем тега (<c>string</c>) или список имен (<c>List&lt;string&gt;</c>) конфига: инспектор рисует чипы и выбор из
    /// реестра тегов вместо текста.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TagNameAttribute : PropertyAttribute
    {
        public TagNameAttribute()
            : base(applyToCollection: true)
        {
        }
    }
}
