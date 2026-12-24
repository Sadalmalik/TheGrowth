using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Entities;
using UnityEditor;
using UnityEngine;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Правка конфигов сущностей без инспектора (её же вызывают инспектор, пресеты и сборка реестра; тестируется): пресет
    /// вида, смена вида, обязательные компоненты вида (<see cref="RequiredComponents"/>) - дописывание недостающих и запрет
    /// удаления, добавление компонента по типу (один на ключ), порядок; типы компонентов для меню и их проверка. Компоненты
    /// пропавших типов (<see cref="MissingComponentTool"/>) не сдвигаются. Undo и запись ассета - у вызывающего.
    /// </summary>
    public static class EntityModelEditing
    {
#region Kinds

        // Новый конфиг вида с обязательными компонентами (пресет меню создания)
        public static EntityModel CreatePreset(EntityKind kind)
        {
            var model = ScriptableObject.CreateInstance<EntityModel>();
            model.SetKind(kind);
            AddMissingComponents(model);
            return model;
        }

        // Сменить вид: недостающие обязательные компоненты нового вида дописываются, остальные компоненты остаются
        public static List<Type> SetKind(EntityModel model, EntityKind kind)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            model.SetKind(kind);
            return AddMissingComponents(model);
        }

        /// <summary>
        /// Недостающие обязательные компоненты вида - в начало списка в порядке описания; возвращает добавленные типы.
        /// Конфиг с компонентами пропавших типов не меняется (Unity может потерять их данные) - пустой список.
        /// </summary>
        public static List<Type> AddMissingComponents(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            if (HasMissingTypes(model))
                return new List<Type>();

            var missing = RequiredComponents.GetMissing(model);
            for (var i = 0; i < missing.Count; i++)
                model.ComponentList.Insert(i, (ComponentSettings)Activator.CreateInstance(missing[i]));

            return missing;
        }

        public static bool HasMissingTypes(EntityModel model)
        {
            return MissingComponentTool.Find(model).Count > 0;
        }

#endregion


#region Components

        // Компонент обязателен для вида конфига
        public static bool IsRequired(EntityModel model, int index)
        {
            var settings = index >= 0 && index < model.Components.Count ? model.Components[index] : null;
            return settings != null && RequiredComponents.IsRequired(model.Kind, settings.GetType());
        }

        public static bool CanRemove(EntityModel model, int index, out string reason)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            reason = null;
            if (index < 0 || index >= model.Components.Count)
            {
                reason = $"no component {index}";
                return false;
            }

            if (!IsRequired(model, index))
                return CanShift(model, index + 1, model.Components.Count - 1, out reason);

            reason = $"{GetDisplayName(model.Components[index].GetType())} is required for a {model.Kind.ToText()}";
            return false;
        }

        // Удалить компонент; нельзя (CanRemove) - false
        public static bool Remove(EntityModel model, int index)
        {
            if (!CanRemove(model, index, out _))
                return false;

            model.ComponentList.RemoveAt(index);
            return true;
        }

        public static bool CanAdd(EntityModel model, Type type, out string reason)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            if (!IsUsableType(type, out reason))
                return false;

            var key = ComponentKeyAttribute.GetKey(type);
            if (model.FindSettings(key) == null)
                return true;

            reason = $"component '{key}' is already added";
            return false;
        }

        // Добавить компонент типа type в конец; нельзя (CanAdd) - исключение
        public static ComponentSettings Add(EntityModel model, Type type)
        {
            if (!CanAdd(model, type, out var reason))
                throw new InvalidOperationException($"Can't add {type?.Name ?? "null"} to {model}: {reason}");

            var settings = (ComponentSettings)Activator.CreateInstance(type);
            model.ComponentList.Add(settings);
            return settings;
        }

        public static bool CanMove(EntityModel model, int from, int to, out string reason)
        {
            var count = model.Components.Count;
            reason = null;
            if (to < 0)
                reason = "The component is the first";
            else if (to >= count)
                reason = "The component is the last";
            else if (from < 0 || from >= count)
                reason = $"no component {from}";

            return reason == null && CanShift(model, Math.Min(from, to), Math.Max(from, to), out reason);
        }

        // Переставить компонент; нельзя (CanMove) или место то же - false
        public static bool Move(EntityModel model, int from, int to)
        {
            if (from == to || !CanMove(model, from, to, out _))
                return false;

            var list = model.ComponentList;
            var settings = list[from];
            list.RemoveAt(from);
            list.Insert(to, settings);
            return true;
        }

        // Имя типа для инспектора: без "Settings", с пробелами
        public static string GetDisplayName(Type type)
        {
            var name = type.Name;
            if (name.EndsWith("Settings", StringComparison.Ordinal) && name.Length > "Settings".Length)
                name = name.Substring(0, name.Length - "Settings".Length);

            return ObjectNames.NicifyVariableName(name);
        }

        // Номера компонентов first..last можно менять: данные пропавшего типа привязаны к номеру (MissingComponentTool)
        private static bool CanShift(EntityModel model, int first, int last, out string reason)
        {
            reason = null;
            foreach (int index in MissingComponentTool.Find(model))
            {
                if (index < first || index > last)
                    continue;

                reason = $"The place of component {index} (missing type) would change and its data would be lost";
                return false;
            }

            return true;
        }

#endregion


#region Types

        // Конкретные наследники ComponentSettings из сборок игры (без тестовых), по имени
        public static List<Type> FindComponentTypes()
        {
            return TypeCache.GetTypesDerivedFrom<ComponentSettings>()
                .Where(type => !type.IsAbstract && !type.IsGenericTypeDefinition && ScriptRegistry.IsScriptAssembly(type.Assembly))
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToList();
        }

        // Тип можно добавить в конфиг: конкретный, [Serializable], с конструктором без параметров и ключом
        public static bool IsUsableType(Type type, out string reason)
        {
            reason = null;
            if (type == null || !typeof(ComponentSettings).IsAssignableFrom(type))
                reason = $"{type?.Name ?? "null"} is not a component settings type";
            else if (type.IsAbstract || type.IsGenericTypeDefinition)
                reason = $"{type.Name} is abstract or generic";
            else if (!type.IsDefined(typeof(SerializableAttribute), false))
                reason = $"{type.Name} is not [Serializable]";
            else if (type.GetConstructor(Type.EmptyTypes) == null)
                reason = $"{type.Name} has no parameterless constructor";

            if (reason != null)
                return false;

            var key = ComponentKeyAttribute.GetKey(type);
            if (key == null)
                reason = $"{type.Name} has no [ComponentKey] attribute";
            else if (!ComponentKeyAttribute.IsValidKey(key))
                reason = $"{type.Name} has invalid key '{key}': expected lowercase latin letters, digits and '_'";

            return reason == null;
        }

        // Ошибки типов компонентов: тип нельзя использовать (IsUsableType), один ключ у двух типов
        public static List<string> CheckComponentTypes(IEnumerable<Type> types)
        {
            var errors = new List<string>();
            var byKey = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (var type in types)
            {
                if (!IsUsableType(type, out var reason))
                {
                    errors.Add(reason);
                    continue;
                }

                var key = ComponentKeyAttribute.GetKey(type);
                if (byKey.TryGetValue(key, out var other))
                    errors.Add($"component key '{key}' is used by {other.FullName} and {type.FullName}");
                else
                    byKey.Add(key, type);
            }

            return errors;
        }

#endregion
    }
}
