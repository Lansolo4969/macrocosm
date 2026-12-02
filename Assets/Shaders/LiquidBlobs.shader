// 여러 개의 방울이 가까워지면 서로 녹아 붙는 액체(메타볼).
// 방울 목록(_Blobs: xy = 월드 좌표, z = 반지름)은 스크립트가 프레임마다 넘긴다.
// 플레이어 아트와 같은 격자로 픽셀화하고, 같은 두 톤(밝은 속 + 한 톤 어두운 테두리)으로 칠한다.
Shader "Macrocosm/LiquidBlobs"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _RimShade ("Rim Shade", Range(0, 1)) = 0.87
        _RimWidth ("Rim Width", Float) = 0.06
        _Blend ("Blend Distance", Float) = 0.22
        _PixelsPerUnit ("Pixels Per Unit", Float) = 64
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define MAX_BLOBS 64

            fixed4 _Color;
            float _RimShade;
            float _RimWidth;
            float _Blend;
            float _PixelsPerUnit;
            float4 _Blobs[MAX_BLOBS];
            int _BlobCount;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 world : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            // 두 거리장을 부드럽게 합친다: 가까운 방울끼리 목이 이어진다
            float smoothMin(float a, float b, float k)
            {
                float h = max(k - abs(a - b), 0.0) / k;
                return min(a, b) - h * h * k * 0.25;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 스프라이트와 같은 크기의 픽셀 격자에 맞춘다
                float2 p = (floor(i.world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                float d = 1000.0;
                for (int k = 0; k < MAX_BLOBS; k++)
                {
                    if (k >= _BlobCount) break;
                    d = smoothMin(d, length(p - _Blobs[k].xy) - _Blobs[k].z, _Blend);
                }

                clip(-d);

                fixed4 col = _Color;
                col.rgb *= d > -_RimWidth ? _RimShade : 1.0;
                return col;
            }
            ENDCG
        }
    }
}
