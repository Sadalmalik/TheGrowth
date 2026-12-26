using System;
using System.Collections.Generic;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Scripting;
using UnityEngine;

namespace TheGrowth.Core.Variables
{
    // Поле объявления, к которому относится ошибка
    public enum VariableErrorField
    {
        Name,
        Scope,
        Type,
        Default,
        PreviousNames,
    }

    // Ошибка объявления переменной: конфиг, имя переменной (может быть пустым), поле, сообщение
    public readonly struct VariableError
    {
        public VariableDeclarations Source { get; }

        public string Variable { get; }

        public VariableErrorField Field { get; }

        // Прежнее имя с ошибкой; ошибка другого поля - null
        public string PreviousName { get; }

        public string Message { get; }

        public VariableError(
            VariableDeclarations source,
            string variable,
            VariableErrorField field,
            string message,
            string previousName = null)
        {
            Source = source;
            Variable = variable;
            Field = field;
            Message = message;
            PreviousName = previousName;
        }

        public override string ToString()
        {
            var source = Source != null ? Source.Id : "<no config>";
            return string.IsNullOrEmpty(Variable)
                ? $"{source}: {Message}"
                : $"{source}: variable '{Variable}': {Message}";
        }
    }

    /// <summary>
    /// Все объявления переменных (глобальная область): поиск по имени и по прежнему имени. Строится один раз из конфигов
    /// <see cref="VariableDeclarations"/> и проверяет их: имя - идентификатор языка, имена и прежние имена уникальны по всем
    /// конфигам и областям, значение по умолчанию подходит к типу. Объявление с неверным именем в поиск не попадает, при
    /// дубле остаётся первое в порядке реестра, при неверном значении по умолчанию - нулевое значение типа; ошибки -
    /// <see cref="Errors"/>, в лог - при добавлении в контейнер (<see cref="Init"/>).
    /// </summary>
    public sealed class VariableCatalog : SharedObject
    {
        private readonly List<VariableDeclaration> m_Declarations = new List<VariableDeclaration>();
        private readonly Dictionary<string, VariableDeclaration> m_ByName = new Dictionary<string, VariableDeclaration>(
            StringComparer.Ordinal);
        private readonly Dictionary<string, VariableDeclaration> m_ByPreviousName = new Dictionary<string, VariableDeclaration>(
            StringComparer.Ordinal);
        private readonly List<VariableError> m_Errors = new List<VariableError>();

        public VariableCatalog(IEnumerable<VariableDeclarations> sources)
        {
            if (sources == null)
                throw new ArgumentNullException(nameof(sources));

            var owners = new Dictionary<string, VariableDeclarations>(StringComparer.Ordinal);
            var pending = new List<(VariableDeclarations Source, VariableDeclaration Declaration)>();
            foreach (var source in sources)
            {
                if (source == null)
                    continue;

                foreach (var declaration in source.Variables)
                {
                    if (declaration != null && Add(source, declaration, owners))
                        pending.Add((source, declaration));
                }
            }

            foreach (var (source, declaration) in pending)
                AddPreviousNames(source, declaration, owners);
        }

        // Объявления из реестра контента
        public static VariableCatalog FromContent(IContentRegistry content)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));

            return new VariableCatalog(content.GetAll<VariableDeclarations>());
        }

        // Объявления без ошибок, в порядке конфигов
        public IReadOnlyList<VariableDeclaration> Declarations => m_Declarations;

        public IReadOnlyList<VariableError> Errors => m_Errors;

        public override void Init()
        {
            foreach (var error in m_Errors)
                Debug.LogError($"[Variables] {error}", error.Source);
        }

        public bool TryGet(string name, out VariableDeclaration declaration)
        {
            if (name != null)
                return m_ByName.TryGetValue(name, out declaration);

            declaration = null;
            return false;
        }

        public VariableDeclaration Get(string name)
        {
            if (TryGet(name, out var declaration))
                return declaration;

            throw new KeyNotFoundException($"Variable '{name}' is not declared");
        }

        // Переменная, у которой previousName - прежнее имя
        public bool TryGetRenamed(string previousName, out VariableDeclaration declaration)
        {
            if (previousName != null)
                return m_ByPreviousName.TryGetValue(previousName, out declaration);

            declaration = null;
            return false;
        }

        /// <summary>Ошибка ссылки на переменную по имени; null - объявлена и подходит по области.</summary>
        /// <param name="scope">Нужная область; null - любая.</param>
        /// <param name="declaration">Объявление, если имя есть в реестре (область может не подходить).</param>
        public string CheckName(string name, VariableScope? scope, out VariableDeclaration declaration)
        {
            if (TryGet(name, out declaration))
            {
                return scope == null || declaration.Scope == scope
                    ? null
                    : $"variable '{name}' has scope '{declaration.Scope.ToText()}', expected '{scope.Value.ToText()}'";
            }

            if (string.IsNullOrEmpty(name))
                return "variable name is empty";

            return TryGetRenamed(name, out VariableDeclaration renamed)
                ? $"variable '{name}' is renamed to '{renamed.Name}'"
                : $"variable '{name}' is not declared";
        }

#region Checks

        private bool Add(
            VariableDeclarations source,
            VariableDeclaration declaration,
            Dictionary<string, VariableDeclarations> owners)
        {
            var name = declaration.Name;
            if (!ScriptSyntax.IsIdentifier(name))
            {
                Error(
                    source,
                    name,
                    VariableErrorField.Name,
                    string.IsNullOrEmpty(name)
                        ? "name is empty"
                        : "name is not an identifier (letters, digits, '_', not starting with a digit)");
                return false;
            }

            bool isScopeKnown = Enum.IsDefined(typeof(VariableScope), declaration.Scope);
            if (!isScopeKnown || !Enum.IsDefined(typeof(VariableType), declaration.Type))
            {
                Error(
                    source,
                    name,
                    isScopeKnown ? VariableErrorField.Type : VariableErrorField.Scope,
                    $"unknown scope or type ({(int)declaration.Scope}, {(int)declaration.Type})");
                return false;
            }

            if (owners.TryGetValue(name, out var other))
            {
                Error(source, name, VariableErrorField.Name, $"is declared twice (also in {Describe(other)})");
                return false;
            }

            // Неверное значение по умолчанию - ошибка конфига, но переменная остается: скрипты с ней разбираются,
            // значение по умолчанию - нулевое (VariableDeclaration.DefaultValue).
            if (!declaration.TryParseDefault(out _, out var error))
                Error(source, name, VariableErrorField.Default, error);

            owners.Add(name, source);
            m_ByName.Add(name, declaration);
            m_Declarations.Add(declaration);
            return true;
        }

        // После всех имен: прежнее имя не совпадает ни с одним текущим и не повторяется
        private void AddPreviousNames(
            VariableDeclarations source,
            VariableDeclaration declaration,
            Dictionary<string, VariableDeclarations> owners)
        {
            foreach (var previous in declaration.PreviousNames)
            {
                if (!ScriptSyntax.IsIdentifier(previous))
                {
                    PreviousNameError(source, declaration, previous, "is not an identifier");
                    continue;
                }

                if (m_ByName.ContainsKey(previous))
                {
                    PreviousNameError(
                        source,
                        declaration,
                        previous,
                        $"is the name of a declared variable (in {Describe(owners[previous])})");
                    continue;
                }

                if (m_ByPreviousName.TryGetValue(previous, out var other))
                {
                    PreviousNameError(source, declaration, previous, $"is also a previous name of '{other.Name}'");
                    continue;
                }

                m_ByPreviousName.Add(previous, declaration);
            }
        }

        private void Error(VariableDeclarations source, string variable, VariableErrorField field, string message)
        {
            m_Errors.Add(new VariableError(source, variable, field, message));
        }

        private void PreviousNameError(
            VariableDeclarations source,
            VariableDeclaration declaration,
            string previousName,
            string message)
        {
            m_Errors.Add(
                new VariableError(
                    source,
                    declaration.Name,
                    VariableErrorField.PreviousNames,
                    $"previous name '{previousName}' {message}",
                    previousName ?? string.Empty));
        }

        private static string Describe(VariableDeclarations source)
        {
            return source != null ? $"'{source.Id}'" : "<no config>";
        }

#endregion
    }
}
