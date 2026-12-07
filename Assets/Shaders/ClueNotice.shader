Shader "UI/Clue Notice"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Fragment
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float4 Over(float4 background, float3 color, float opacity)
            {
                return float4(color * opacity, opacity) + background * (1.0 - opacity);
            }

            // Four tapered points, with rounded valleys between the points.
            float Spark(float2 p, float2 size)
            {
                float2 distance = abs(p) / size;
                float shape = sqrt(distance.x) + sqrt(distance.y);
                return 1.0 - smoothstep(0.88, 1.04, shape);
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                float2 uv = input.uv;
                float x = abs(uv.x - 0.5);
                // Keep the top and bottom straight while feathering the left and right ends.
                float endFade = 1.0 - smoothstep(0.27, 0.48, x);
                float heightFade = 1.0 - smoothstep(0.30, 0.35, abs(uv.y - 0.43));
                float body = endFade * heightFade * 0.74;
                float4 art = float4(0.0, 0.0, 0.0, body);

                float y = uv.y - 0.666;
                float span = (1.0 - smoothstep(0.23, 0.38, x)) * smoothstep(0.018, 0.039, x);
                float rule = (1.0 - smoothstep(0.004, 0.009, abs(y))) * span;
                float glow = exp(-abs(y) * 61.0) * span * 0.20;
                float dash = Spark(float2(x - 0.198, y), float2(0.013, 0.065));
                float small = Spark(float2(x - 0.229, y), float2(0.008, 0.042));
                float tiny = Spark(float2(x - 0.250, y), float2(0.005, 0.028));
                float gem = abs(uv.x - 0.5) / 0.011 + abs(y) / 0.041;
                float diamond = (1.0 - smoothstep(0.98, 1.16, gem)) * smoothstep(0.49, 0.73, gem);

                float4 decoration = Over(float4(0, 0, 0, 0), float3(0.87, 0.90, 0.93), glow);
                decoration = Over(decoration, float3(0.85, 0.87, 0.90), rule * 0.78);
                decoration = Over(decoration, float3(1.0, 1.0, 1.0), max(diamond, max(dash, max(small, tiny))));
                decoration *= 0.93;
                return (decoration + art * (1.0 - decoration.a)) * input.color.a;
            }
            ENDCG
        }
    }
}
