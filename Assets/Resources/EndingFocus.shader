Shader "UI/Ending Focus"
{
    Properties
    {
        [PerRendererData] _MainTex ("Room Texture", 2D) = "white" {}
        _FocusMip ("Defocus Level", Float) = 0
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _FocusMip;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, fixed4 color : COLOR)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.uv = uv;
                output.color = color;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 center = tex2Dlod(_MainTex, float4(input.uv, 0, _FocusMip));
                fixed4 soft = tex2Dlod(_MainTex, float4(input.uv, 0, _FocusMip + 0.8));
                return lerp(center, soft, 0.35) * input.color;
            }
            ENDCG
        }
    }
}
