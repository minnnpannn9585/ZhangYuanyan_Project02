Shader "UI/Final Ending Film"
{
    Properties
    {
        [PerRendererData] _MainTex ("Film Frame", 2D) = "white" {}
        _Opacity ("Opacity", Range(0, 1)) = 0
        _Reveal ("Vertical Reveal", Range(0, 1)) = 0
        _FilmTime ("Playback Time", Float) = 0
        _SourceCrop ("Source Crop", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Opacity;
            float _Reveal;
            float _FilmTime;
            float4 _SourceCrop;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 tint : COLOR;
            };

            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, fixed4 tint : COLOR)
            {
                Varyings result;
                result.position = UnityObjectToClipPos(vertex);
                result.uv = uv;
                result.tint = tint;
                return result;
            }

            float hash(float2 v)
            {
                return frac(sin(dot(v, float2(127.1, 311.7))) * 43758.5453);
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float tick = floor(_FilmTime * 18.0);
                float weave = hash(float2(tick, 0.24)) - 0.5;
                float2 shifted = saturate(uv + float2(weave * 0.0019, sin(tick * 1.71) * 0.0008));
                float3 rgb = tex2D(_MainTex, _SourceCrop.xy + shifted * _SourceCrop.zw).rgb;
                float luma = dot(rgb, float3(0.2126, 0.7152, 0.0722));
                float3 warm = pow(saturate(luma), 0.87) * float3(1.18, 0.91, 0.60);
                rgb = lerp(rgb, warm, 0.77) * 0.93 + float3(0.064, 0.041, 0.021);
                rgb *= 0.934 + hash(float2(tick, 7.0)) * 0.132;
                rgb += (hash(floor(uv * float2(850.0, 480.0)) + tick) - 0.5) * 0.054;

                float scratchTick = floor(_FilmTime * 6.4);
                float scratchX = 0.05 + 0.90 * hash(float2(scratchTick, 2.0));
                float wander = (uv.y - 0.5) * 0.003 + sin(uv.y * 31.0) * 0.0008;
                float scratch = (1.0 - smoothstep(0.0005, 0.0021, abs(uv.x - scratchX + wander))) *
                    step(0.13, hash(float2(scratchTick, 3.0))) *
                    smoothstep(0.03, 0.25, uv.y) * (1.0 - smoothstep(0.80, 0.99, uv.y));
                float fineX = 0.03 + 0.94 * hash(float2(scratchTick, 5.0));
                float fineScratch = (1.0 - smoothstep(0.00025, 0.00125, abs(uv.x - fineX - wander))) *
                    step(0.28, hash(float2(scratchTick, 6.0))) *
                    smoothstep(0.24, 0.50, uv.y) * (1.0 - smoothstep(0.93, 1.0, uv.y));

                float2 dustSpace = uv * float2(76.0, 51.0);
                float2 cell = floor(dustSpace);
                float2 mark = float2(hash(cell + float2(tick, 1.0)), hash(cell + float2(2.0, tick)));
                float speck = (1.0 - smoothstep(0.038, 0.17, length(frac(dustSpace) - mark))) *
                    step(0.974, hash(cell + tick));
                float vignette = 1.0 - 0.23 * smoothstep(0.22, 0.72, length(uv - 0.5));
                rgb = rgb * vignette * (1.0 - saturate(scratch * 0.73 + fineScratch * 0.61 + speck * 0.78));

                float scanEdge = 1.015 - _Reveal * 1.03;
                float reveal = smoothstep(scanEdge - 0.012, scanEdge + 0.012, uv.y);
                return fixed4(saturate(rgb), _Opacity * reveal * input.tint.a);
            }
            ENDCG
        }
    }
}
