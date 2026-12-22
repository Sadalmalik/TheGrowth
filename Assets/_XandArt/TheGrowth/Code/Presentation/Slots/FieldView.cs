using TheGrowth.Model.Graphs;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Graphs;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Поле на сцене: по графу (<see cref="Graph"/> того же объекта) создаёт вьюхи клеток из префаба и вьюхи слотов связей -
    /// в середине связи, +Z вдоль неё. Созданное уходит вместе со сценой.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graph))]
    public sealed class FieldView : MonoBehaviour, ILocationBehaviour
    {
        [SerializeField]
        private SlotView m_CellPrefab;

        [SerializeField]
        private SlotView m_LinkPrefab;

        public void OnLocationInit()
        {
            var graph = GetComponent<Graph>().Model;
            if (graph == null)
                return;

            foreach (var slot in graph.Slots)
                Create(m_CellPrefab, SlotIds.Field(slot.Id), slot.Position, Quaternion.identity);

            foreach (var link in graph.Links)
                CreateLink(graph, link);
        }

        private void CreateLink(GraphModel graph, GraphLink link)
        {
            var a = graph.FindSlot(link.SlotA);
            var b = graph.FindSlot(link.SlotB);
            if (a == null || b == null)
                return;

            var direction = b.Position - a.Position;
            direction.y = 0f;
            Create(
                m_LinkPrefab,
                SlotIds.Link(link.Id),
                (a.Position + b.Position) * 0.5f,
                direction == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(direction));
        }

        private void Create(SlotView prefab, string id, Vector3 position, Quaternion rotation)
        {
            var view = Instantiate(prefab, transform);
            view.transform.SetLocalPositionAndRotation(position, rotation);
            view.Initialize(id);
        }
    }
}
