using TheGrowth.Core.Scripting;

namespace TheGrowth.EditorTools.Scripting
{
    // Результат правки: новое дерево и блок, который станет выбранным
    public sealed class ScriptEdit
    {
        /// <param name="selected">Команда нового дерева; null - выбора нет.</param>
        public ScriptEdit(ScriptFile file, Command selected = null)
        {
            File = file;
            Selected = selected;
        }

        /// <param name="selectedPath"><see cref="ScriptBlock.Path"/> в новом дереве; такого блока нет - внешний.</param>
        public ScriptEdit(ScriptFile file, string selectedPath)
        {
            File = file;
            SelectedPath = selectedPath;
        }

        public ScriptFile File { get; }

        public Command Selected { get; }

        public string SelectedPath { get; }
    }
}
