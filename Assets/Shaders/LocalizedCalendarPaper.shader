Shader "UI/Localized Calendar Paper"
{
    Properties
    {
        [PerRendererData] _MainTex ("Paper", 2D) = "white" {}
        _InkArea1 ("First text area", Vector) = (0, 0, 0, 0)
        _InkArea2 ("Second text area", Vector) = (0, 0, 0, 0)
        _PaperSample ("Blank paper", Vector) = (0.5, 0.5, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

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
                float2 canvasPosition : TEXCOORD1;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _InkArea1, _InkArea2, _PaperSample, _ClipRect;

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.canvasPosition = input.position.xy;
                output.color = input.color;
                return output;
            }

            bool InArea(float2 uv, float4 bounds)
            {
                return all(uv > bounds.xy) && all(uv < bounds.zw);
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                fixed4 art = tex2D(_MainTex, input.uv);
                // Replace dark ink inside the two text areas. The red stamp, fingerprint,
                // pale creases and silhouette keep their source pixels.
                if (InArea(input.uv, _InkArea1) || InArea(input.uv, _InkArea2))
                {
                    float darkInk = 1.0 - smoothstep(0.50, 0.69, max(art.r, max(art.g, art.b)));
                    float blueInk = smoothstep(0.0, 0.018, art.b - art.r);
                    art.rgb = lerp(art.rgb, tex2D(_MainTex, _PaperSample.xy).rgb, darkInk * blueInk);
                }
                #ifdef UNITY_UI_CLIP_RECT
                art.a *= UnityGet2DClipping(input.canvasPosition, _ClipRect);
                #endif
                return art * input.color;
            }
            ENDCG
        }
    }
}
