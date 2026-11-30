// 음악 스펙트럼(이퀄라이저) 벽. _Bars[] (0~1)를 SpectrumWall이 매 프레임 FMOD FFT로 채운다.
// 가운데에서 위아래로 퍼지는 막대(칸 나뉜 LED 막대) + 막대 높이를 잇는 물결 선. 가산 합성(투명한 벽).
Shader "Solve/Spectrum"
{
    Properties
    {
        _BarCount ("Bar Count", Range(4, 64)) = 48
        [HDR] _ColorLow ("Color Low", Color) = (1, 0.2, 0.8, 1)
        [HDR] _ColorHigh ("Color High", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1.2
        _Gap ("Bar Gap", Range(0, 0.9)) = 0.3
        _Segments ("Segments", Range(4, 64)) = 22
        _SegmentGap ("Segment Gap", Range(0, 0.9)) = 0.3
        [Toggle] _Mirror ("Mirror (up & down)", Float) = 1
        _WaveAmount ("Wave Line", Range(0, 2)) = 1
        _WaveWidth ("Wave Width", Range(0.001, 0.05)) = 0.01
        _EdgeFade ("Edge Fade", Range(0, 0.4)) = 0.12
        _BaseAlpha ("Idle Glow", Range(0, 0.5)) = 0.06
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Bars[64];
            float _BarCount;
            float4 _ColorLow, _ColorHigh;
            float _Intensity, _Gap, _Segments, _SegmentGap, _Mirror, _WaveAmount, _WaveWidth, _EdgeFade, _BaseAlpha;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float BarAt (int i) { return _Bars[clamp(i, 0, 63)]; }

            fixed4 frag (v2f i) : SV_Target
            {
                float count = clamp(_BarCount, 1, 64);
                float x = i.uv.x * count;
                int id = (int)floor(x);
                float fx = frac(x);
                float v = saturate(BarAt(id));

                // 가운데에서 위아래(거울) 또는 바닥에서 위로
                float y = _Mirror > 0.5 ? abs(i.uv.y - 0.5) * 2 : i.uv.y;

                float barMask = step(_Gap * 0.5, fx) * step(fx, 1 - _Gap * 0.5);
                float fill = step(y, v);
                float seg = step(frac(y * _Segments), 1 - _SegmentGap);
                float bar = barMask * fill * seg;

                float3 col = lerp(_ColorLow.rgb, _ColorHigh.rgb, saturate(y / max(v, 0.001)) * 0.8) * bar;

                // 막대 높이를 부드럽게 잇는 물결 선(위·아래)
                float vNext = saturate(BarAt(id + 1));
                float vs = lerp(v, vNext, smoothstep(0, 1, fx));
                float wy = _Mirror > 0.5 ? 0.5 + vs * 0.5 : vs;
                float wyMirror = _Mirror > 0.5 ? 0.5 - vs * 0.5 : -1;
                float waveLine = smoothstep(_WaveWidth, 0, abs(i.uv.y - wy)) + smoothstep(_WaveWidth, 0, abs(i.uv.y - wyMirror));
                col += _ColorHigh.rgb * waveLine * _WaveAmount;

                // 가로 양끝 페이드 + 꺼져 있을 때 은은한 바탕
                float edge = smoothstep(0, max(_EdgeFade, 0.0001), min(i.uv.x, 1 - i.uv.x));
                col += _ColorLow.rgb * _BaseAlpha * barMask * seg;

                return fixed4(col * _Intensity * edge, 1);
            }
            ENDCG
        }
    }
}
