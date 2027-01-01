// grass tufts on the race and combat tracks' land (terrain details, meshes by GrassKit): each tuft takes the colour of the very
// ground it stands on (RaceGround.hlsl), so meadow and blades are one surface; dark at the root, light at the tip, dry
// where the land is dry, none on snow. Tufts shrink into the ground with distance instead of popping out.
// Vertex colour: r height in the tuft 0..1, g flower or seed head, b a random per blade
Shader "CarParty/Race Grass"
{
    Properties
    {
        _GrassLush ("Grass lush", Color) = (0.25, 0.46, 0.12, 1)
        _GrassDry ("Grass dry", Color) = (0.55, 0.55, 0.26, 1)
        _GrassDark ("Grass dark patches", Color) = (0.13, 0.3, 0.08, 1)
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.5
        _FlowerColor ("Flowers", Color) = (0.95, 0.82, 0.25, 1)
        _Straw ("Blades' own colour, alpha: how much of the ground's it replaces", Color) = (0.8, 0.68, 0.36, 0)
        _Snow ("Snow", Range(0, 1)) = 0
        _SnowLine ("Snow line (world y)", Float) = 40
        _FadeFrom ("Shrinks from (m)", Float) = 50
        _FadeTo ("Gone by (m)", Float) = 85
        _Sway ("Sway", Range(0, 2)) = 1
        _Backlight ("Light through the blades", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassLush, _GrassDry, _GrassDark, _FlowerColor, _Straw;
            float _DryAmount, _Snow, _SnowLine, _FadeFrom, _FadeTo, _Sway, _Backlight;
        CBUFFER_END

        float _MapWind;

        #define _DirtColor half4(0, 0, 0, 1)
        #define _RockColor half4(0, 0, 0, 1)
        #define _RockDark half4(0, 0, 0, 1)
        #define _Flowers 0.0
        #define _Strata 0.0
        #define _Lichen 0.0
        #include "RaceShared.hlsl"
        #include "RaceGround.hlsl"

        struct GrassAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 colour : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 GrassPlace(GrassAttributes input, out float3 foot)
        {
            float3 p = TransformObjectToWorld(input.positionOS.xyz);
            foot = TransformObjectToWorld(float3(0, 0, 0));
            float stands = 1.0 - smoothstep(_FadeFrom, _FadeTo, distance(foot, _WorldSpaceCameraPos));
            stands *= 1.0 - smoothstep(0.1, 0.35, RaceSnow(foot, float3(0, 1, 0), 0.5));
            stands *= 1.0 - 0.82 * GroundPressFlat(foot);
            p = lerp(foot, p, stands);
            float h = input.colour.r;
            float t = _Time.y, phase = dot(foot.xz, float2(0.31, 0.23));
            float gust = 0.5 + 0.5 * sin(t * 1.3 + phase * 0.4) * sin(t * 0.53 + phase * 0.7);
            float lean = _MapWind * _Sway * h * h * (gust * 0.13 + sin(t * 5.1 + phase * 6.0 + input.colour.b * 4.0) * 0.02);
            p.xz += float2(0.8, 0.6) * lean * stands;
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 colourFog : TEXCOORD2;
                half height : TEXCOORD3;
            };

            Varyings Vert(GrassAttributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 foot;
                o.positionWS = GrassPlace(input, foot);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                // shaded as the ground is, with a little of the blade's own turn
                o.normalWS = normalize(lerp(float3(0, 1, 0), TransformObjectToWorldNormal(input.normalOS), 0.3));
                float unused;
                half3 ground = (half3)RaceGrassColour(foot.xz, 0.0, 1.0, unused);
                ground = lerp(ground, _Straw.rgb * (0.85 + 0.3 * MapNoise(foot.xz * 0.2)), _Straw.a);
                half h = input.colour.r;
                half3 blade = ground * lerp(0.62, 1.22, h) * (0.9 + 0.2 * input.colour.b);
                // the tips of some go to straw
                blade = lerp(blade, _GrassDry.rgb, h * step(0.72, input.colour.b) * 0.35 * (1.0 - _Straw.a));
                half3 petal = lerp(_FlowerColor.rgb, half3(0.94, 0.92, 0.86), step(0.55, MapHash21(floor(foot.xz * 0.6))));
                o.colourFog = half4(lerp(blade, petal, input.colour.g), ComputeFogFactor(o.positionCS.z));
                o.height = h;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = RaceLit(input.positionWS, input.positionCS, input.colourFog.a, normalize(input.normalWS), input.colourFog.rgb, 0, 0.08, lerp(0.6, 1.0, input.height));
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half through = saturate(dot(-GetWorldSpaceNormalizeViewDir(input.positionWS), sun.direction)) * sun.shadowAttenuation * input.height;
                colour += input.colourFog.rgb * sun.color * through * _Backlight;
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            float4 Vert(GrassAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 foot;
                return TransformWorldToHClip(GrassPlace(input, foot));
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            float4 Vert(GrassAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 foot;
                return TransformWorldToHClip(GrassPlace(input, foot));
            }

            half4 Frag() : SV_Target
            {
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(float3(0, 1, 0)) * 0.5 + 0.5)), 0);
                #else
                    return half4(0, 1, 0, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
