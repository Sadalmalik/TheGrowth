using System;
using System.Collections.Generic;
using TheGrowth.Core.Scripting.Text;

namespace TheGrowth.Core.Scripting
{
    // Значения enum в языке: имя и необязательная запись из ScriptTokenAttribute
    public sealed class ScriptEnum
    {
        private readonly List<ScriptEnumMember> m_Members;

        public Type Type { get; }

        public IReadOnlyList<ScriptEnumMember> Members
            => m_Members;

        internal ScriptEnum(Type type, List<ScriptEnumMember> members)
        {
            Type = type;
            m_Members = members;
        }

        public bool TryGetMember(object value, out ScriptEnumMember member)
        {
            foreach (var candidate in m_Members)
            {
                if (Equals(candidate.Value, value))
                {
                    member = candidate;
                    return true;
                }
            }

            member = null;
            return false;
        }
    }

    public sealed class ScriptEnumMember
    {
        public string Name { get; }

        public object Value { get; }

        // Запись из ScriptTokenAttribute; null - только имя
        public string Token { get; }

        // Токены записи; пусто, если записи нет
        public IReadOnlyList<Token> TokenSequence { get; }

        // Что печатает принтер
        public string PrintText
            => Token ?? Name;

        // Печатается слитно с предыдущим словом (2.5m)
        public bool IsSuffix { get; }

        internal ScriptEnumMember(
            string name,
            object value,
            string token,
            IReadOnlyList<Token> tokenSequence,
            bool isSuffix)
        {
            Name = name;
            Value = value;
            Token = token;
            TokenSequence = tokenSequence;
            IsSuffix = isSuffix;
        }

        public override string ToString()
        {
            return Token == null ? Name : $"{Name} ({Token})";
        }
    }
}
