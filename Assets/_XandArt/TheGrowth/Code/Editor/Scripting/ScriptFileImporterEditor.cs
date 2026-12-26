using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Инспектор <c>.script</c> / <c>.dialog</c>: редактор скрипта (<see cref="ScriptFileView"/>). Настроек импорта у файла нет,
    /// поэтому нет и "Apply" / "Revert".
    /// </summary>
    [CustomEditor(typeof(ScriptFileImporter))]
    public sealed class ScriptFileImporterEditor : ScriptedImporterEditor
    {
        public override bool showImportedObject => false;

        protected override bool needsApplyRevert => false;

        public override VisualElement CreateInspectorGUI()
        {
            return new ScriptFileView(((AssetImporter)target).assetPath);
        }
    }
}
