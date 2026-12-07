Shader "UI/Notebook Cover"
{
    Properties
    {
        [PerRendererData] _MainTex ("Notebook", 2D) = "white" {}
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
            float4 _ClipRect;

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.canvasPosition = input.position.xy;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                fixed4 art = tex2D(_MainTex, input.uv) * input.color;
                // The cover art also contains the pull tab. Mask only its silhouette
                // so the separate, moving tab is the sole visible copy.
                float2 p = float2(input.uv.x, 1 - input.uv.y) * 1024;
                float top = 874 - 0.027 * (p.x - 401);
                float leftEdge = 394 + 3.55 * (p.y - 874);
                float rightEdge = 748 - 0.37 * (p.y - 865);
                float insideTab = min(p.y - top, min(p.x - leftEdge, rightEdge - p.x));
                art.a *= 1 - smoothstep(-0.7, 0.7, insideTab);
                #ifdef UNITY_UI_CLIP_RECT
                art.a *= UnityGet2DClipping(input.canvasPosition, _ClipRect);
                #endif
                return art;
            }
            ENDCG
        }
    }
}
