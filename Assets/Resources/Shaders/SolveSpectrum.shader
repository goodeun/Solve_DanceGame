// 음악 스펙트럼(이퀄라이저) 벽. _Bars[] (0~1)를 SpectrumWall이 매 프레임 FMOD FFT로 채운다.
// 가운데에서 위아래로 퍼지는 막대(칸 나뉜 LED 막대). 켜진 칸만 보이고 나머지는 완전히 투명(가산 합성).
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
        _EdgeFade ("Edge Fade", Range(0, 0.4)) = 0.12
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
            float _Intensity, _Gap, _Segments, _SegmentGap, _Mirror, _EdgeFade;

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

                // 가로 양끝 페이드
                float edge = smoothstep(0, max(_EdgeFade, 0.0001), min(i.uv.x, 1 - i.uv.x));

                return fixed4(col * _Intensity * edge, 1);
            }
            ENDCG
        }
    }
}
