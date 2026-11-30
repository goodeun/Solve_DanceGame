// 월드 캔버스 홀로그램용 UI 셰이더(Image/RawImage). 가산 합성 + 흐르는 스캔라인 + 깜빡임 + 아래로 갈수록 옅어짐.
// MonitorHologramJudge가 홀로그램 빛(빔)·바탕에 쓴다.
Shader "Solve/HologramUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _ScanCount ("Scanlines", Float) = 90
        _ScanSpeed ("Scan Speed", Float) = 1.2
        _ScanStrength ("Scan Strength", Range(0, 1)) = 0.45
        _Flicker ("Flicker", Range(0, 0.6)) = 0.12
        _VerticalFade ("Fade toward bottom", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        ZTest [unity_GUIZTestMode]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Color;
            float _ScanCount, _ScanSpeed, _ScanStrength, _Flicker, _VerticalFade;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash (float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float scan = 1 - _ScanStrength * (0.5 + 0.5 * sin((i.uv.y * _ScanCount - _Time.y * _ScanSpeed * 10)));
                float flick = 1 - _Flicker * hash(floor(_Time.y * 24));
                float fade = lerp(1, i.uv.y, _VerticalFade);
                c.a *= scan * flick * fade;
                return c;
            }
            ENDCG
        }
    }
}
