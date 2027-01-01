// short grass tufts drawn instanced round the camera on grass ground (Fx.MapGrass). The tuft mesh's vertex colour r is
// how far up the blade a vertex is (0 root, 1 tip). Colour is the ground's grass (RaceGround.hlsl's RaceGrassColour, which
// Map Track Palette draws its grass with) at the tuft's root, so tufts match the ground they stand on; each tuft a little
// lighter or darker, tips warmer where a gust passes. They sway with the wind, and towards _GrassFar they take the ground's
// colour and light outright as they shrink away, so no ring of grass follows the camera
Shader "Hidden/CarParty/Map Grass"
{
    Properties
    {
        _GrassLush ("Grass lush", Color) = (0.35, 0.6, 0.15, 1)
        _GrassDry ("Grass dry", Color) = (0.66, 0.64, 0.36, 1)
        _GrassDark ("Grass dark patches", Color) = (0.2, 0.4, 0.1, 1)
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.2
        _GrassFar ("Gone at (m)", Float) = 34
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            // no _SCREEN_SPACE_OCCLUSION: the tufts draw no depth-normals, so the SSAO under them is the ground's; the root
            // darkening below stands in for it
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            #include "Assets/_Game/Shaders/GroundPress.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassLush, _GrassDry, _GrassDark;
                float _DryAmount, _GrassFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 groundUp : TEXCOORD1;   // xyz the ground's grass at the root, w up the blade
                float4 tuft : TEXCOORD2;       // x fog, y gust 0..1, z how far it has gone over to the ground, w this tuft's value
            };

            // RaceGrassColour (RaceGround.hlsl) without its 10 cm blades and flowers, which a tuft is too big to take
            float3 GroundGrass(float2 w)
            {
                float drift = MapFbm(w * (1.0 / 60.0) + 3.7);
                float patchy = MapFbm(w * (1.0 / 11.0) + 11.2);
                float clump = MapNoise(w * (1.0 / 1.1) + 5.1);
                float dry = smoothstep(0.42, 0.8, drift * 0.75 + patchy * 0.35) * _DryAmount;
                float3 c = lerp(_GrassLush.rgb, _GrassDry.rgb, dry);
                c = lerp(c, _GrassDark.rgb, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
                return c * (0.84 + 0.32 * clump);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float up = input.color.r;
                float dist = distance(root, _WorldSpaceCameraPos);
                float near = 1.0 - smoothstep(_GrassFar * 0.7, _GrassFar, dist);
                near *= 1.0 - 0.82 * GroundPressFlat(root);
                float3 p = TransformObjectToWorld(input.positionOS.xyz * float3(1, near, 1));
                // wind: slow gusts rolling over the field, the tips bending most
                float gust = MapNoise(root.xz * 0.08 + _Time.y * 0.35);
                float sway = (sin(_Time.y * 2.1 + root.x * 0.7 + root.z * 0.5) * 0.5 + gust) * up * up * near;
                p.xz += float2(0.12, 0.07) * sway;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                // all of it from the root alone: the same for every vertex of a tuft
                o.groundUp = float4(GroundGrass(root.xz), up);
                float value = 1.0 + (MapHash21(root.xz * 1.37 + 0.71) - 0.5) * 0.16;
                float toGround = smoothstep(_GrassFar * 0.45, _GrassFar * 0.8, dist);
                o.tuft = float4(ComputeFogFactor(o.positionCS.z), gust, toGround, value);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ground = input.groundUp.xyz;
                float up = input.groundUp.w;
                float toGround = input.tuft.z;
                // dark at the root where the tuft shades itself, lighter tips; ±8 % tuft to tuft
                float3 albedo = ground * input.tuft.w * lerp(0.55, 1.12, up);
                // tips catching the light warmer and richer, more so in a gust; only on green-to-yellow grass, so a
                // themed map's grey or sand grass keeps its colour
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                float warm = up * up * (0.15 + 0.35 * input.tuft.y) * saturate((albedo.g - albedo.b) * 4.0);
                float3 rich = max(lum + (albedo - lum) * 1.3, 0.0) * float3(1.12, 1.07, 0.82);
                albedo = lerp(albedo, rich, warm);
                albedo = lerp(albedo, ground, toGround);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                // blades lit as a soft field: mostly from above, the sun wrapped round; far off, as the ground is lit
                float3 n = float3(0, 1, 0);
                float facing = dot(n, sun.direction);
                float wrap = lerp(saturate(facing * 0.6 + 0.4), saturate(facing), toGround);
                half3 light = sun.color * (wrap * sun.shadowAttenuation) + SampleSH(n);
                half3 colour = MixFog((half3)albedo * light, input.tuft.x);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
