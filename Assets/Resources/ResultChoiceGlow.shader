Shader "UI/Result Choice Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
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

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 SamplePremultiplied(float2 uv)
            {
                half4 sprite = tex2D(_MainTex, uv);
                sprite.rgb *= sprite.a;
                return sprite;
            }

            half4 SampleRing(float2 uv, float2 radius)
            {
                float2 diagonal = radius * 0.7071;
                return (SamplePremultiplied(uv + float2(radius.x, 0))
                      + SamplePremultiplied(uv - float2(radius.x, 0))
                      + SamplePremultiplied(uv + float2(0, radius.y))
                      + SamplePremultiplied(uv - float2(0, radius.y))
                      + SamplePremultiplied(uv + diagonal)
                      + SamplePremultiplied(uv - diagonal)
                      + SamplePremultiplied(uv + float2(diagonal.x, -diagonal.y))
                      + SamplePremultiplied(uv + float2(-diagonal.x, diagonal.y))) * 0.125;
            }

            half4 Frag(Fragment input) : SV_Target
            {
                half4 artwork = SamplePremultiplied(input.uv);
                float2 pixel = max(_MainTex_TexelSize.xy, fwidth(input.uv));
                half4 halo = SampleRing(input.uv, pixel * 2.0) * 0.28
                           + SampleRing(input.uv, pixel * 4.5) * 0.10;
                half4 result = artwork + halo * (1.0 - artwork.a);
                return result * half4(input.color.rgb, 1.0) * input.color.a;
            }
            ENDCG
        }
    }
}
