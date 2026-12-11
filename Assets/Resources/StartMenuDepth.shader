Shader "UI/Start Menu Depth"
{
    Properties
    {
        [PerRendererData] _MainTex ("Artwork", 2D) = "white" {}
        _Blur ("Blur in texels", Float) = 0
        _DeskFocus ("Desktop depth", Float) = 0
        _TearMask ("Tear isolation", Float) = 0
        _PhotoGustAge ("Portrait gust time", Float) = -1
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

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Blur, _DeskFocus, _TearMask, _PhotoGustAge;

            Fragment Vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float4 SampleArtwork(float2 uv)
            {
                float2 sampleUV = uv;
                float lift = 0.0;
                if (_PhotoGustAge >= 0.0)
                {
                    // The free tip moves first. The bend travels a little way toward the thumb.
                    float fromHand = saturate((0.386 - uv.y + 0.27 * (0.54 - uv.x)) / 0.16);
                    float phase = _PhotoGustAge - (1.0 - fromHand) * 0.19;
                    float bend = smoothstep(0.18, 1.0, fromHand) *
                        lerp(0.65, 1.0, 1.0 - smoothstep(0.0, 0.115, abs(uv.x - 0.532)));
                    float rise = smoothstep(0.0, 0.31, phase);
                    float fall = 1.0 - smoothstep(0.34, 1.10, phase);
                    lift = bend * rise * fall;
                    float lean = 1.0 - 2.0 * smoothstep(0.25, 0.82, phase);
                    sampleUV -= float2(0.0023 * lean, 0.0125) * lift;
                }

                float4 art = tex2D(_MainTex, sampleUV);
                if (_TearMask > 0.5)
                {
                    float luminance = max(art.r, max(art.g, art.b));
                    float water = smoothstep(0.24, 0.42, luminance) *
                        smoothstep(-0.045, 0.02, art.b - art.r);
                    if (_TearMask > 1.5)
                    {
                        art.a *= water;
                    }
                    else
                    {
                        // The water is painted just next to the sleeve and fingers.
                        float2 p = float2(uv.x, 1.0 - uv.y) * float2(1600, 900);
                        bool upper = p.x >= 763 && p.x <= 789 && p.y <= 116;
                        bool falling = p.x >= 775 && p.x <= 803 && p.y >= 477 && p.y <= 530;
                        bool impact = p.x >= 773 && p.x <= 807 && p.y >= 548 && p.y <= 585;
                        if (upper || falling || impact)
                            art.a *= 1.0 - water;
                    }
                }
                art.rgb = lerp(art.rgb, float3(0.82, 0.88, 1.0), 0.045 * lift);
                art.rgb *= art.a;
                if (lift > 0.001)
                {
                    // The desk shadow stays near the resting edge as the paper rises.
                    float shadow = tex2D(_MainTex, uv - float2(0.002, -0.004) * lift).a;
                    art.a += (1.0 - art.a) * shadow * (0.18 * lift);
                }
                return art;
            }

            fixed4 Frag(Fragment input) : SV_Target
            {
                float4 art = SampleArtwork(input.uv);
                float depth = smoothstep(0.09, 0.54, abs(input.uv.y - 0.42));
                float radius = _Blur + depth * _DeskFocus;
                if (radius > 0.01)
                {
                    float2 step = radius * abs(_MainTex_TexelSize.xy);
                    art *= 0.24;
                    art += 0.12 * (
                        SampleArtwork(input.uv + float2(step.x, 0)) +
                        SampleArtwork(input.uv - float2(step.x, 0)) +
                        SampleArtwork(input.uv + float2(0, step.y)) +
                        SampleArtwork(input.uv - float2(0, step.y)));
                    art += 0.07 * (
                        SampleArtwork(input.uv + step) +
                        SampleArtwork(input.uv - step) +
                        SampleArtwork(input.uv + float2(step.x, -step.y)) +
                        SampleArtwork(input.uv + float2(-step.x, step.y)));
                }
                return art * float4(input.color.rgb * input.color.a, input.color.a);
            }
            ENDCG
        }
    }
}
