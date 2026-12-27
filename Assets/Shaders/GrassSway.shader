Shader "MikuEscape/GrassSway"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
        _SwaySpeed ("Sway Speed", Float) = 1.8
        _SwayStrength ("Sway Strength", Float) = 0.11
        _SwayScale ("Sway Scale", Float) = 0.45
        _BladeHeight ("Blade Height (model space)", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            float _SwaySpeed;
            float _SwayStrength;
            float _SwayScale;
            float _BladeHeight;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;

                // 世界空间位置 + 风机相位（按世界坐标错开，每丛草摆得不同步）
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                // 草根不动、叶尖摆幅最大：用模型自身高度归一化（缩放不影响）
                float h = saturate(input.positionOS.y / max(_BladeHeight, 0.0001));
                float sway = h * h;

                float phase = posWS.x * _SwayScale + posWS.z * _SwayScale * 0.73;
                float wind = sin(_Time.y * _SwaySpeed + phase)
                           + 0.45 * sin(_Time.y * _SwaySpeed * 2.17 + phase * 1.7 + 1.3);

                posWS.x += wind * _SwayStrength * sway;
                posWS.z += cos(phase * 0.8 + _Time.y * _SwaySpeed * 0.7) * _SwayStrength * 0.55 * sway;

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(c.a - _Cutoff);

                float3 n = normalize(input.normalWS);
                Light light = GetMainLight();
                // 半兰伯特：背面也有基础亮度，避免草叶明暗过硬
                half ndl = saturate(dot(n, light.direction)) * 0.55 + 0.45;
                half3 sh = SampleSH(n);
                half3 col = c.rgb * (light.color * ndl + sh * 0.65);
                col = MixFog(col, input.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
