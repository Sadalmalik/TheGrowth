using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Content;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Variables
{
    // Инспектор конфига объявлений: Id и таблица переменных (VariableDeclarationsField)
    [CustomEditor(typeof(VariableDeclarations))]
    public sealed class VariableDeclarationsEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(new PropertyField(serializedObject.FindProperty("m_Id")));

            var errors = new VariableDeclarationErrors(
                (VariableDeclarations)target,
                ContentCatalogTool.LoadAssets<VariableDeclarations>());
            var variables = new VariableDeclarationsField(serializedObject.FindProperty("m_Variables"), errors);
            variables.style.marginTop = 6f;
            root.Add(variables);
            return root;
        }
    }
}
