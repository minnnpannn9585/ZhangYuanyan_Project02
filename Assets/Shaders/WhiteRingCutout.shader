Shader "UI/White Ring Cutout"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ring Reference", 2D) = "black" {}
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

            sampler2D _MainTex;

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                // Preserve the original antialiased edges and turn the black backdrop into alpha.
                fixed3 reference = tex2D(_MainTex, input.uv).rgb;
                fixed luminance = dot(reference, fixed3(0.299, 0.587, 0.114));
                fixed alpha = smoothstep(0.10, 0.91, luminance) * step(input.uv.x, 0.965);
                return fixed4(input.color.rgb, input.color.a * alpha);
            }
            ENDCG
        }
    }
}
