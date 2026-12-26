using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Variables;

namespace TheGrowth.EditorTools.Variables
{
    /// <summary>
    /// Ошибки правимого конфига объявлений по полям: проверка <see cref="VariableCatalog"/> вместе с остальными конфигами.
    /// Правимый конфиг - последним: имя, занятое в другом конфиге, - ошибка здесь. Результат хранится до
    /// <see cref="Update"/>. Ключ - имя, а не строка: повтор имени виден у всех строк с этим именем.
    /// </summary>
    public sealed class VariableDeclarationErrors
    {
        private readonly VariableDeclarations m_Edited;
        private readonly List<VariableDeclarations> m_Sources;
        private readonly Dictionary<(VariableErrorField Field, string Variable), string> m_Errors =
            new Dictionary<(VariableErrorField Field, string Variable), string>();
        private readonly Dictionary<(string Variable, string PreviousName), string> m_PreviousNameErrors =
            new Dictionary<(string Variable, string PreviousName), string>();
        private readonly HashSet<int> m_OwnerRows = new HashSet<int>();

        /// <param name="all">Все конфиги проекта; правимого среди них может не быть.</param>
        public VariableDeclarationErrors(VariableDeclarations edited, IEnumerable<VariableDeclarations> all)
        {
            m_Edited = edited;
            m_Sources = all.Where(source => source != edited).Append(edited).ToList();
        }

        public void Update()
        {
            m_Errors.Clear();
            m_PreviousNameErrors.Clear();
            var catalog = new VariableCatalog(m_Sources);
            var usedPreviousNames = new HashSet<string>();

            // Ошибки имен в каталоге раньше ошибок прежних имен
            foreach (var error in catalog.Errors)
            {
                if (error.Source == m_Edited)
                {
                    m_Errors.TryAdd((error.Field, error.Variable ?? string.Empty), error.Message);
                    if (error.PreviousName != null)
                        m_PreviousNameErrors.TryAdd((error.Variable, error.PreviousName), error.Message);
                }

                // Прежнее имя занято и у переменной, которая так называется: каталог сообщает только о владельце прежнего
                if (error.PreviousName == null || !catalog.TryGet(error.PreviousName, out _))
                    continue;

                usedPreviousNames.Add(error.PreviousName);
                m_Errors.TryAdd(
                    (VariableErrorField.Name, error.PreviousName),
                    $"is also a previous name of '{error.Variable}' (in '{error.Source.Id}')");
            }

            UpdateOwners(catalog, usedPreviousNames);
        }

        // Повтор имени каталог отдает первому объявлению: строка с ошибкой имени - владелец, только если это она
        private void UpdateOwners(VariableCatalog catalog, HashSet<string> usedPreviousNames)
        {
            m_OwnerRows.Clear();
            for (var i = 0; i < m_Edited.Variables.Count; i++)
            {
                var declaration = m_Edited.Variables[i];
                if (usedPreviousNames.Contains(declaration.Name))
                    continue;

                if (Get(VariableErrorField.Name, declaration.Name) == null
                    || (catalog.TryGet(declaration.Name, out VariableDeclaration owner) && owner == declaration))
                    m_OwnerRows.Add(i);
            }
        }

        /// <summary>
        /// Имя принадлежит строке, и сейвы с ним - ее: имя допустимо, не занято другим конфигом и не прежнее у другой
        /// переменной. При повторе внутри конфига владелец - первая строка: новые добавляются в конец.
        /// </summary>
        public bool OwnsName(int index)
        {
            return m_OwnerRows.Contains(index);
        }

        // Ошибка поля переменной; null - нет. PreviousNames - первая из ошибок прежних имен
        public string Get(VariableErrorField field, string variable)
        {
            return m_Errors.TryGetValue((field, variable ?? string.Empty), out string message) ? message : null;
        }

        public string GetPreviousName(string variable, string previousName)
        {
            var key = (variable ?? string.Empty, previousName ?? string.Empty);
            return m_PreviousNameErrors.TryGetValue(key, out string message) ? message : null;
        }
    }
}
