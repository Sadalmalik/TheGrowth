// Фон карты-окна для SpriteRenderer: картинка лежит на глубине _Depth за плоскостью карты и смещается от угла зрения. Все
// считается по лучу из камеры в плоскости карты, без stencil: перекрывающиеся карты друг на друга не влияют. Спрайт - одна
// картинка на текстуру (не атлас), пропорции карты.
Shader "TheGrowth/Card Window"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [NoScaleOffset] _MaskTex ("Window (alpha)", 2D) = "white" {}
        _Depth ("Depth, card widths", Range(0, 2)) = 0.35
        _Zoom ("Picture size, cards", Range(1, 2)) = 1.35
        _Aspect ("Card width / height", Float) = 0.7
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Back
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LayerVertex
            #pragma fragment LayerFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float3 ray : TEXCOORD7;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Depth;
                float _Zoom;
                float _Aspect;
            CBUFFER_END

            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);

            Varyings LayerVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                // Луч по осям спрайта, но в мировом масштабе: глубина не зависит от масштаба узла
                float3 scale = float3(
                    length(UNITY_MATRIX_M._m00_m10_m20),
                    length(UNITY_MATRIX_M._m01_m11_m21),
                    length(UNITY_MATRIX_M._m02_m12_m22));
                o.ray = (input.positionOS - TransformWorldToObject(GetCameraPositionWS())) * scale;

                // Отражены вершины, а не UV
                o.ray.xy *= unity_SpriteProps.xy;
                return o;
            }

            half4 LayerFragment(Varyings input) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv).a;

                // Сдвиг точки на глубине _Depth; к краю картинки приближается плавно и за него не выходит
                float2 slope = input.ray.xy / max(abs(input.ray.z), 0.0001);
                float2 shift = slope * _Depth * float2(1, _Aspect);
                float limit = max((_Zoom - 1) * 0.5, 0.0001);
                shift = limit * shift / (limit + abs(shift));
                input.uv = 0.5 + (input.uv - 0.5 + shift) / _Zoom;

                half4 color = CommonUnlitFragment(input, input.color);
                color.a *= mask;
                return color;
            }
            ENDHLSL
        }
    }
}
