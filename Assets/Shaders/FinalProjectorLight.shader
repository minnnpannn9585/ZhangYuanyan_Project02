Shader "UI/Final Projector Light"
{
    Properties
    {
        [PerRendererData] _MainTex ("Room Artwork", 2D) = "white" {}
        _Power ("Lamp Power", Range(0, 1)) = 0
        _BeamReach ("Beam Reach", Range(0, 1)) = 0
        _WallReach ("Wall Reveal", Range(0, 1)) = 0
        _Wall ("Projection bounds", Vector) = (0.17, 0.425, 0.83, 0.96)
        _ReelAngles ("Reel Angles", Vector) = (0, 0, 0, 0)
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
            float _Power;
            float _BeamReach;
            float _WallReach;
            float4 _Wall;
            float4 _ReelAngles;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, fixed4 color : COLOR)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.uv = uv;
                output.color = color;
                return output;
            }

            float2 RotateFace(float2 uv, float2 center, float2 radius, float angle)
            {
                float2 p = (uv - center) / radius;
                float sine, cosine;
                sincos(angle, sine, cosine);
                float2 rotated = float2(cosine * p.x + sine * p.y, -sine * p.x + cosine * p.y);
                return lerp(uv, center + rotated * radius, 1.0 - smoothstep(0.78, 1.0, length(p)));
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 center = (_Wall.xy + _Wall.zw) * 0.5;
                float2 aspect = float2(1.78, 1.0);
                float2 halfSize = (_Wall.zw - _Wall.xy) * 0.5 * aspect;
                const float cornerRadius = 0.009;
                float2 edge = abs(uv - center) * aspect - halfSize + cornerRadius;
                float distance = length(max(edge, 0.0)) + min(max(edge.x, edge.y), 0.0) - cornerRadius;
                float picture = 1.0 - smoothstep(-0.012, 0.013, distance);
                float spill = 1.0 - smoothstep(-0.003, 0.030, distance);
                float2 fromCenter = (uv - center) / ((_Wall.zw - _Wall.xy) * 0.5);
                float brightness = 1.0 - 0.14 * saturate(dot(fromCenter, fromCenter) * 0.6);
                float wallFront = lerp(_Wall.y - 0.065, _Wall.w + 0.065, _WallReach);
                float wallReveal = 1.0 - smoothstep(wallFront - 0.035, wallFront + 0.03, uv.y);

                const float2 leftReel = float2(0.451, 0.264);
                const float2 rightReel = float2(0.547, 0.279);
                float2 artworkUv = RotateFace(uv, leftReel, float2(0.043, 0.092), _ReelAngles.x);
                artworkUv = RotateFace(artworkUv, rightReel, float2(0.043, 0.096), _ReelAngles.y);
                float3 room = tex2D(_MainTex, artworkUv).rgb * input.color.rgb;

                // The lamp is behind the visible reels. Its cone meets the bottom corners of the image.
                const float sourceY = 0.246;
                float travel = max(0.01, _Wall.y - sourceY);
                float cone = saturate((uv.y - sourceY) / travel);
                float beamFront = sourceY + (travel + 0.043) * _BeamReach;
                float beamReveal = 1.0 - smoothstep(beamFront - 0.030, beamFront + 0.012, uv.y);
                float left = lerp(0.443, _Wall.x, cone);
                float right = lerp(0.561, _Wall.z, cone);
                float beamEdge = min(uv.x - left, right - uv.x);
                float beam = smoothstep(-0.010, 0.022, beamEdge) *
                    smoothstep(sourceY, sourceY + 0.026, uv.y) *
                    (1.0 - smoothstep(_Wall.y, _Wall.y + 0.016, uv.y));
                float leftSilhouette = length((uv - float2(0.450, 0.263)) / float2(0.050, 0.098));
                float rightSilhouette = length((uv - float2(0.544, 0.280)) / float2(0.053, 0.111));
                float silhouette = min(leftSilhouette, rightSilhouette);
                // Resolve the narrow band around the reel outlines against the original art.
                float originalRed = tex2D(_MainTex, uv).r;
                float wallBehindReels = smoothstep(0.084, 0.168, originalRed);
                float rim = lerp(0.985, 1.055, 1.0 - wallBehindReels);
                beam *= smoothstep(rim - 0.018, rim + 0.014, silhouette);
                float light = (picture * brightness * 0.48 + spill * 0.035) * wallReveal +
                    beam * beamReveal * (0.12 + cone * 0.08);
                return fixed4(saturate(room + float3(1.0, 0.84, 0.64) * light * _Power), input.color.a);
            }
            ENDCG
        }
    }
}
