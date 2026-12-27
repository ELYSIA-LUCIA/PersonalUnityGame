Shader "Skybox/PanoramaStretch"
{
    Properties
    {
        _Tex ("Cubemap", Cube) = "" {}
        _Exposure ("Exposure", Float) = 1.0
        _VerticalScale ("Vertical Scale", Range(0.1, 1.0)) = 0.3
        _VerticalOffset ("Vertical Offset", Range(0.0, 1.0)) = 0.6
        _Rotation ("Y Rotation", Float) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            samplerCUBE _Tex;
            float _Exposure;
            float _VerticalScale;
            float _VerticalOffset;
            float _Rotation;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                // 绕世界 Y 旋转，便于对齐太阳方位
                float c = cos(_Rotation * 0.01745329);
                float s = sin(_Rotation * 0.01745329);
                float3 rd = float3(d.x * c + d.z * s, d.y, -d.x * s + d.z * c);

                // 把全景上半球（-1..1 方向）压缩映射到天空区域，
                // 使俯视/水平方向也采样到蓝天白云，而不是全景下半部的灰蓝地面
                // 直接映射到上半球 [0,1]（y=0 地平线，y=1 天顶），避免采到全景下半部的灰蓝地面
                float y = saturate(rd.y * _VerticalScale + _VerticalOffset);
                float3 sampleDir = normalize(float3(rd.x, y, rd.z));
                return texCUBE(_Tex, sampleDir) * _Exposure;
            }
            ENDCG
        }
    }
}
