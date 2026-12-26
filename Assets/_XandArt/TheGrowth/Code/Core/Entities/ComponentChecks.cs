using System;
using System.Collections.Generic;

namespace TheGrowth.Core.Entities
{
    /// <summary>
    /// Ошибки списка компонентов конфига (для валидатора контента и одноразового лога реестра): пустой элемент или пропавший
    /// тип, тип без ключа или с неверным ключом, повторяющийся ключ. Такие компоненты у экземпляра не создаются. У ошибки -
    /// номер компонента в списке.
    /// </summary>
    public static class ComponentChecks
    {
        public static List<ComponentError> Check(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var errors = new List<ComponentError>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var components = model.Components;
            for (var i = 0; i < components.Count; i++)
            {
                var settings = components[i];
                if (settings == null)
                {
                    errors.Add(new ComponentError(i, $"component {i} is empty or its type is missing"));
                    continue;
                }

                var type = settings.GetType();
                var key = settings.Key;
                if (key == null)
                {
                    errors.Add(new ComponentError(i, $"component {type.Name} has no [ComponentKey] attribute"));
                }
                else if (!ComponentKeyAttribute.IsValidKey(key))
                {
                    errors.Add(
                        new ComponentError(
                            i,
                            $"component {type.Name} has invalid key '{key}': expected lowercase latin letters, digits and '_'"));
                }
                else if (!keys.Add(key))
                {
                    errors.Add(new ComponentError(i, $"component '{key}' is added twice"));
                }
            }

            return errors;
        }
    }

    // Ошибка компонента с номером Index в списке конфига
    public readonly struct ComponentError
    {
        public int Index { get; }

        public string Message { get; }

        public ComponentError(int index, string message)
        {
            Index = index;
            Message = message;
        }
    }
}
