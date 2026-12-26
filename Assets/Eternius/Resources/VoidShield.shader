// A bubble of void: nearly clear in the middle, burning at the edge, with dark and bright
// wisps crawling over it.
Shader "Eternius/VoidShield"
{
    Properties
    {
        _Colour ("Colour", Color) = (0.56, 0.12, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Colour;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 local : TEXCOORD2;
            };

            float hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            float noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float wobble = noise(v.positionOS.xyz * 5.0 + float3(0, -_Time.y * 1.7, 0)) - 0.5;
                float3 p = v.positionOS.xyz + v.normalOS * wobble * 0.05;
                float3 world = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(world);
                o.local = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float edge = 1.0 - abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                // twist the pattern round the bubble as it rises
                float a = i.local.y * 4.0 + _Time.y * 0.9;
                float3 p = float3(i.local.x * cos(a) - i.local.z * sin(a), i.local.y - _Time.y * 0.25, i.local.x * sin(a) + i.local.z * cos(a));
                float n = noise(p * 7.0) * 0.65 + noise(p * 15.0 + _Time.y) * 0.35;
                float wisp = smoothstep(0.55, 0.8, n);
                float rim = pow(saturate(edge), 2.6);
                float3 glow = _Colour.rgb * (rim * 1.7 + wisp * (0.25 + edge * 0.9));
                // the dark patches dim what is behind them without hiding the hero
                float shade = saturate(rim * 0.5 + smoothstep(0.45, 0.2, n) * edge * 0.55);
                return half4(glow, shade);
            }
            ENDHLSL
        }
    }
}
