using UnityEngine;
using UnityEngine.Rendering;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Рисует плоский узел (лицо - к -Z узла, как у спрайта) только камерам перед ним. Шейдер Spine рисует обе стороны, и
    /// модель была бы видна поверх рубашки карты. Решается для каждой камеры перед её отрисовкой, поэтому переворот и
    /// вращение не отстают на кадр.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public sealed class FrontSideOnly : MonoBehaviour
    {
        private Renderer m_Renderer;

        private void OnEnable()
        {
            m_Renderer = GetComponent<Renderer>();
            RenderPipelineManager.beginCameraRendering += HandleCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleCameraRendering;
            m_Renderer.forceRenderingOff = false;
        }

        private void HandleCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            m_Renderer.forceRenderingOff = !IsVisibleFrom(camera.transform, camera.orthographic);
        }

        private bool IsVisibleFrom(Transform viewer, bool isOrthographic)
        {
            var direction = isOrthographic ? viewer.forward : transform.position - viewer.position;
            return Vector3.Dot(direction, transform.forward) > 0f;
        }
    }
}
