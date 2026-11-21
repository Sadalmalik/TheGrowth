using System;

namespace TheGrowth.Core.Variables
{
    // Тип значения переменной
    public enum VariableType
    {
        Bool,
        Int,
        String,
    }

    // Где живет значение переменной
    public enum VariableScope
    {
        // Игра: система сессии, секция variables слота. В скриптах - $имя
        Game,

        // Карта: у владельца (IVariableOwner), сохраняется вместе с ним. В скриптах - [узел].имя
        Card,

        // Профиль игрока: вне слотов, общий для всех сохранений (открытые концовки, галерея). В скриптах - $имя
        Profile,

        /// <summary>
        /// Экспедиция: пока идёт экспедиция (<see cref="IExpeditionVariables"/>), сохраняется вместе с ней; при старте - значения по
        /// умолчанию, в конце удаляются. В скриптах - <c>$имя</c>.
        /// </summary>
        Expedition,
    }

    public static class VariableTypes
    {
        // Тип значения в коде: bool, int, string
        public static Type ToClrType(this VariableType type)
        {
            return type switch
            {
                VariableType.Bool => typeof(bool),
                VariableType.Int => typeof(int),
                VariableType.String => typeof(string),
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown variable type"),
            };
        }

        // Имя типа в сообщениях: bool, int, string
        public static string ToText(this VariableType type)
        {
            return type switch
            {
                VariableType.Bool => "bool",
                VariableType.Int => "int",
                VariableType.String => "string",
                _ => type.ToString(),
            };
        }

        // Имя типа значения в сообщениях; не тип переменной - имя типа .NET
        public static string ToText(Type type)
        {
            if (type == typeof(bool))
                return "bool";

            if (type == typeof(int))
                return "int";

            return type == typeof(string) ? "string" : type?.Name ?? "null";
        }

        // Значение по умолчанию типа: false, 0, ""
        public static object GetZeroValue(this VariableType type)
        {
            return type switch
            {
                VariableType.Bool => false,
                VariableType.Int => 0,
                _ => string.Empty,
            };
        }

        public static string ToText(this VariableScope scope)
        {
            return scope switch
            {
                VariableScope.Game => "game",
                VariableScope.Card => "card",
                VariableScope.Profile => "profile",
                VariableScope.Expedition => "expedition",
                _ => scope.ToString(),
            };
        }
    }
}
