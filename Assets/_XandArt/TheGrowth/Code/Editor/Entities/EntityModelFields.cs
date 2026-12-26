using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;

namespace TheGrowth.EditorTools.Entities
{
    // Пути сериализованных полей EntityModel: по ним инспектор находит поле ошибки (ConfigProblem)
    public static class EntityModelFields
    {
        public const string Id = "m_Id";
        public const string Kind = "m_Kind";
        public const string Script = "m_ScriptId";
        public const string Tags = "m_Tags";
        public const string Variables = "m_Variables";
        public const string Components = "m_Components";

        public static string GetElementPath(string list, int index)
        {
            return $"{list}.Array.data[{index}]";
        }

        // Компонент settings конфига или его поле field
        public static string GetComponentPath(EntityModel model, ComponentSettings settings, string field = null)
        {
            var path = GetElementPath(Components, IndexOf(model.Components, settings));
            return field != null ? $"{path}.{field}" : path;
        }

        private static int IndexOf(IReadOnlyList<ComponentSettings> components, ComponentSettings settings)
        {
            for (var i = 0; i < components.Count; i++)
            {
                if (components[i] == settings)
                    return i;
            }

            throw new ArgumentException("The component is not in the config", nameof(settings));
        }
    }
}
