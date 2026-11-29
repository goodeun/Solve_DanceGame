// 전광판(LED 도트) 셰이더. _MainTex(다른 카메라가 찍은 RenderTexture)를 칸(Cells)마다 한 점으로 샘플링해
// 동그란 LED 도트로 그린다. 스캔라인이 흐르고, 가끔 가로줄이 밀리는 글리치·깜빡임으로 홀로그램 느낌.
// LedBillboard가 실행 시 만든다. 값은 머티리얼(또는 LedBillboard)에서 조정.
Shader "Solve/LedScreen"
{
    Properties
    {
        _MainTex ("Camera Texture", 2D) = "black" {}
        _Cells ("Cells (x, y)", Vector) = (96, 64, 0, 0)
        _DotRadius ("Dot Radius", Range(0.1, 0.7)) = 0.42
        _DotSoftness ("Dot Softness", Range(0.01, 0.4)) = 0.12
        _Brightness ("Brightness", Range(0, 6)) = 2.2
        _Gamma ("Gamma", Range(0.3, 2)) = 0.85
        _Levels ("Color Levels (posterize)", Range(2, 32)) = 8
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _BackColor ("Back (between dots)", Color) = (0.02, 0.01, 0.05, 0.55)
        _ScanSpeed ("Scan Speed", Float) = 0.35
        _ScanStrength ("Scan Strength", Range(0, 1)) = 0.3
        _Flicker ("Flicker", Range(0, 0.5)) = 0.06
        _Glitch ("Glitch", Range(0, 0.1)) = 0.02
        _EdgeFade ("Edge Fade", Range(0, 0.2)) = 0.03
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Cells;
            float _DotRadius, _DotSoftness, _Brightness, _Gamma, _Levels;
            float4 _Tint, _BackColor;
            float _ScanSpeed, _ScanStrength, _Flicker, _Glitch, _EdgeFade;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 cells = max(_Cells.xy, 1);
                float2 cell = i.uv * cells;
                float2 id = floor(cell);
                float2 f = frac(cell) - 0.5;

                // 가끔 가로줄이 옆으로 밀리는 글리치
                float tick = floor(_Time.y * 14);
                float rowPick = step(0.965, hash(float2(id.y * 0.37, tick)));
                float shift = rowPick * (hash(float2(tick, id.y)) - 0.5) * _Glitch * 40;

                float2 suv = (id + 0.5) / cells;
                suv.x += shift / cells.x * 4;
                float3 c = tex2D(_MainTex, suv).rgb;
                c = pow(max(c, 0), _Gamma) * _Brightness;
                c = floor(c * _Levels + 0.5) / _Levels;           // LED 계조(돗돗돗)

                // 동그란 도트
                float d = length(f);
                float dotMask = 1 - smoothstep(_DotRadius - _DotSoftness, _DotRadius, d);

                // 흐르는 스캔라인 + 깜빡임
                float scan = 1 - _ScanStrength * (0.5 + 0.5 * sin((i.uv.y + _Time.y * _ScanSpeed) * 6.2831 * 3));
                float flick = 1 - _Flicker * hash(float2(floor(_Time.y * 30), 1.7));

                float3 col = c * _Tint.rgb * dotMask * scan * flick;
                float lum = saturate(max(col.r, max(col.g, col.b)));

                float2 e = min(i.uv, 1 - i.uv);
                float edge = smoothstep(0, max(_EdgeFade, 0.0001), min(e.x, e.y));

                float3 rgb = col + _BackColor.rgb * (1 - dotMask);
                float a = saturate(max(_BackColor.a, lum)) * edge;
                return fixed4(rgb, a);
            }
            ENDCG
        }
    }
}
