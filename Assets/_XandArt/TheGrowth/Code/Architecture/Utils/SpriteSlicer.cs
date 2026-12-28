using UnityEngine;

namespace TheGrowth.Architecture.Utils
{
    [ExecuteAlways]
    public class SpriteSlicer : MonoBehaviour
    {
        private static readonly int mainTex = Shader.PropertyToID("_MainTex");

        [SerializeField]
        private MeshRenderer m_Renderer;
            
        [SerializeField]
        private Material m_BaseMaterial;
        
        [SerializeField]
        private Sprite m_Sprite;

        [SerializeField]
        private bool m_ApplyScale;

        [SerializeField]
        private float m_Scale = 1;

        [SerializeField]
        private bool m_ApplyOffset;

        private Material m_CachedMaterial;
        
        private void Update()
        {
            if (m_Sprite == null) return;
            if (m_Renderer == null) return;
            if (m_BaseMaterial == null) return;

            if (m_CachedMaterial == null)
            {
                m_CachedMaterial = new Material(m_BaseMaterial);
                m_CachedMaterial.SetTexture(mainTex, m_Sprite.texture);
                m_Renderer.material = m_CachedMaterial;
            }
            
            int w = m_Sprite.texture.width;
            int h = m_Sprite.texture.height;
            var dim = m_Sprite.rect;

            m_CachedMaterial.mainTextureScale = new Vector2(dim.width / w, dim.height / h);
            m_CachedMaterial.mainTextureOffset = new Vector2(dim.x / w, dim.y / h);

            if (m_ApplyScale)
                m_Renderer.transform.localScale = m_Scale * new Vector3(dim.width, dim.height, 1) / 100;
            m_Renderer.transform.localPosition = m_ApplyOffset
                ? Vector3.up * ((dim.height / 2) * m_Scale / 100)
                : Vector3.zero;
        }
    }
}