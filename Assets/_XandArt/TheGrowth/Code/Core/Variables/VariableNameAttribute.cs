using System;
using UnityEngine;

namespace TheGrowth.Core.Variables
{
    // Поле конфига (string) с именем объявленной переменной области Scope: инспектор предлагает выбор вместо текста
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class VariableNameAttribute : PropertyAttribute
    {
        public VariableNameAttribute(VariableScope scope)
        {
            Scope = scope;
        }

        public VariableScope Scope { get; }
    }
}
