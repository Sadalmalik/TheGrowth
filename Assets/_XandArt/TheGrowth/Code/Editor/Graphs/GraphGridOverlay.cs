using TheGrowth.Model.Graphs;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Graphs
{
    /// <summary>
    /// Настройки сетки в Scene View - видны, пока активен инструмент Grid: тип, высота рейкаста клеток, у квадратной -
    /// диагонали, у гекса - ориентация; хранятся в конфиге графа, правка отменяется Ctrl+Z. Шаг и размер клетки - общие для
    /// проекта (<see cref="FieldConfig"/>), только для чтения, с кнопкой перехода к конфигу.
    /// </summary>
    [Overlay(typeof(SceneView), OverlayId, "Graph Grid", true)]
    public sealed class GraphGridOverlay : IMGUIOverlay, ITransientOverlay
    {
        public const string OverlayId = "TheGrowth/Graph Grid";

        private static readonly GUIContent StepLabel = new GUIContent(
            "Step",
            "In card sizes, edited in Field Config; in brackets - the cell size along X and Z in local units");

        private static readonly GUIContent SelectConfigLabel = new GUIContent(
            "Select Field Config",
            "The card size and the grid step of the project");

        private static readonly GUIContent RaycastHeightLabel = new GUIContent(
            "Raycast height",
            "Each cell casts a ray down from the start point height plus this offset (local units); no hit — the start point height");

        private static readonly GUIContent DiagonalsLabel = new GUIContent(
            "Diagonals",
            "Link diagonal neighbours too (8 neighbours)");
        private static readonly GUIContent OrientationLabel = new GUIContent(
            "Orientation",
            "Vertex or edge up (up is the local Z axis of the graph)");

        public bool visible
            => GraphToolState.Mode == GraphToolMode.Grid && GetModel() != null;

        public override void OnCreated()
        {
            GraphToolState.Changed += Refresh;
            Undo.undoRedoPerformed += Refresh;
        }

        public override void OnWillBeDestroyed()
        {
            GraphToolState.Changed -= Refresh;
            Undo.undoRedoPerformed -= Refresh;
        }

        public override void OnGUI()
        {
            var model = GetModel();
            if (model == null)
                return;

            var settings = model.EditorSettings;
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 95f;
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(GraphToolsOverlay.Width)))
            {
                EditorGUI.BeginChangeCheck();
                var type = (GridType)EditorGUILayout.EnumPopup("Type", settings.GridType);
                var raycastHeight = EditorGUILayout.FloatField(RaycastHeightLabel, settings.GridRaycastHeight);
                var diagonals = settings.Diagonals;
                var orientation = settings.HexOrientation;
                if (type == GridType.Square)
                    diagonals = EditorGUILayout.Toggle(DiagonalsLabel, diagonals);
                else
                    orientation = (HexOrientation)EditorGUILayout.EnumPopup(OrientationLabel, orientation);

                if (EditorGUI.EndChangeCheck())
                {
                    GraphActions.RecordSettings(model);
                    settings.GridType = type;
                    settings.GridRaycastHeight = raycastHeight;
                    settings.Diagonals = diagonals;
                    settings.HexOrientation = orientation;
                    EditorUtility.SetDirty(model);
                }

                DrawStep();
            }

            EditorGUIUtility.labelWidth = labelWidth;
        }

        private static void DrawStep()
        {
            EditorGUILayout.LabelField(StepLabel, new GUIContent(GetStepText()));
            var config = GraphFieldSettings.FindConfig();
            using (new EditorGUI.DisabledScope(config == null))
            {
                if (!GUILayout.Button(SelectConfigLabel))
                    return;

                Selection.activeObject = config;
                EditorGUIUtility.PingObject(config);
            }
        }

        internal static string GetStepText()
        {
            var cell = GraphFieldSettings.CellSize;
            return $"{GraphFieldSettings.GridStep:0.###} cards ({cell.x:0.###} × {cell.y:0.###})";
        }

        // Объекты Unity сравниваются через ==: в редакторе пустая ссылка может быть "фальшивым null"
        private static GraphModel GetModel()
        {
            var graph = GraphToolState.SelectedGraph;
            return graph != null ? graph.Model : null;
        }

        private void Refresh()
        {
            rootVisualElement?.Q<IMGUIContainer>()?.MarkDirtyRepaint();
        }
    }
}
