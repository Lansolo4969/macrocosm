// HUD 가운데의 별: 유체처럼 끊임없이 일렁이는 표면과, 가장자리에서 이글거리는 불꽃.
// UI Image에 머티리얼로 물려 쓴다. 텍스처 없이 노이즈로 그리고, 픽셀 아트처럼 격자와 단계로 끊는다.
Shader "Macrocosm/HudStar"
{
    Properties
    {
        [HideInInspector] [PerRendererData] _MainTex ("Sprite (unused, UI가 요구한다)", 2D) = "white" {}
        _ColorA ("Dark Color", Color) = (0.62, 0.74, 0.95, 1)
        _ColorB ("Bright Color", Color) = (1, 1, 1, 1)
        _Pixels ("Pixels Across", Float) = 56
        _Steps ("Shade Steps", Float) = 5
        _Radius ("Radius", Range(0, 1)) = 0.72
        _Wobble ("Edge Wobble", Range(0, 0.6)) = 0.22
        _Halo ("Halo Width", Range(0, 0.6)) = 0.2
        _Scale ("Noise Scale", Float) = 3.2
        _Warp ("Flow Strength", Float) = 1.1
        _Speed ("Speed", Float) = 0.7
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _ColorA;
            fixed4 _ColorB;
            float _Pixels;
            float _Steps;
            float _Radius;
            float _Wobble;
            float _Halo;
            float _Scale;
            float _Warp;
            float _Speed;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                return noise(p) * 0.55 + noise(p * 2.03 + 11.3) * 0.3 + noise(p * 4.01 + 5.7) * 0.15;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 픽셀 격자에 맞춘 좌표: 가운데가 0, 가장자리가 1
                float2 p = ((floor(i.uv * _Pixels) + 0.5) / _Pixels - 0.5) * 2.0;
                float r = length(p);
                float t = _Time.y * _Speed;

                // 흐름: 노이즈로 좌표를 휘게 한 뒤 다시 노이즈를 읽는다(서로 다른 방향으로 흘러 일렁인다)
                float2 q = p * _Scale;
                float2 flow = float2(fbm(q + float2(t * 0.6, -t * 0.4)), fbm(q + float2(-t * 0.5, t * 0.7) + 7.0));
                float surface = fbm(q + (flow - 0.5) * 2.0 * _Warp + float2(0.0, -t * 0.3));

                // 가장자리의 불꽃: 바깥으로 흘러 나가며 들쭉날쭉해진다
                float2 dir = r > 0.0001 ? p / r : float2(0, 1);
                float flame = fbm(dir * 2.6 + float2(t * 0.35, 0.0) + r * 1.5 - t * 0.9);
                float edge = _Radius + (flame - 0.5) * _Wobble;

                if (r < edge)
                {
                    // 속: 가운데로 갈수록 밝고, 일렁이는 얼룩이 단계로 끊겨 보인다
                    float v = saturate(surface * 0.9 + (1.0 - r / edge) * 0.45);
                    v = floor(v * _Steps) / (_Steps - 1.0);
                    fixed4 col = lerp(_ColorA, _ColorB, saturate(v));
                    return col * i.color;
                }

                // 바깥의 빛무리
                float halo = 1.0 - (r - edge) / max(_Halo, 0.0001);
                clip(halo - 0.001);
                halo = floor(halo * 3.0 + 0.5) / 3.0;
                fixed4 glow = _ColorA;
                glow.a *= halo * 0.45;
                return glow * i.color;
            }
            ENDCG
        }
    }
}
