using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace TheGrowth.Presentation.Locations
{
    // Черный экран поверх сцены, под окнами UI; клики не перекрывает
    internal sealed class ScreenFade : IDisposable
    {
        // У холста UI - 0
        private const int SortingOrder = -1;

        private readonly Canvas m_Canvas;
        private readonly Image m_Image;

        public ScreenFade(Transform parent)
        {
            m_Canvas = new GameObject("Screen Fade").AddComponent<Canvas>();
            m_Canvas.transform.SetParent(parent, worldPositionStays: false);
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = SortingOrder;

            m_Image = new GameObject("Image").AddComponent<Image>();
            m_Image.raycastTarget = false;
            m_Image.color = Color.clear;
            var rect = m_Image.rectTransform;
            rect.SetParent(m_Canvas.transform, worldPositionStays: false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        // Непрозрачность от from до to за duration секунд; 0 - сразу
        public async UniTask Play(float from, float to, float duration, CancellationToken cancellation)
        {
            for (var time = 0f; time < duration; time += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, time / duration));
                await UniTask.NextFrame(cancellation, cancelImmediately: true);
            }

            SetAlpha(to);
        }

        private void SetAlpha(float alpha)
        {
            m_Image.color = new Color(0f, 0f, 0f, alpha);
        }

        public void Dispose()
        {
            // Сцена могла быть выгружена раньше
            if (m_Canvas != null)
                HierarchyUtils.SafeDestroy(m_Canvas.gameObject);
        }
    }
}
