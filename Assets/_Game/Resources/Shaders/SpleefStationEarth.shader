// planet under the Space Station: a plain ball cap (SpaceStationMap.Cap, its middle at the object's origin) painted by direction, no texture
// flat, crisp-edged shapes in few tones: deep sea, shelf, shallows, beach, lowland, forest, highland, snow; two-tone clouds with their shadow on the ground
Shader "CarParty/Spleef Station Earth"
{
    Properties
    {
        _Deep ("Deep sea", Color) = (0.04, 0.2, 0.47, 1)
        _Shelf ("Shelf sea", Color) = (0.06, 0.36, 0.62, 1)
        _Shallow ("Shallows", Color) = (0.2, 0.66, 0.74, 1)
        _Beach ("Beach", Color) = (0.86, 0.77, 0.52, 1)
        _Low ("Lowland", Color) = (0.38, 0.62, 0.3, 1)
        _Forest ("Forest", Color) = (0.17, 0.44, 0.27, 1)
        _High ("Highland", Color) = (0.56, 0.47, 0.34, 1)
        _Cloud ("Cloud", Color) = (0.97, 0.98, 1, 1)
        _CloudShade ("Cloud, thin", Color) = (0.72, 0.82, 0.93, 1)
        _Haze ("Haze", Color) = (0.42, 0.68, 1, 1)
        _HazeGlow ("Haze glow", Float) = 0.7
        _HazePower ("Haze toward the limb", Float) = 3
        _Lands ("Continents across the ball", Float) = 5.2
        _Sea ("Sea level", Range(0, 1)) = 0.53
        _Clouds ("Clouds across the ball", Float) = 7
        _Cover ("Clear sky", Range(0, 1)) = 0.6
        _Drift ("Clouds drift (ball radii / s)", Float) = 0.0012
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Shelf, _Shallow, _Beach, _Low, _Forest, _High, _Cloud, _CloudShade, _Haze;
            float _HazeGlow, _HazePower, _Lands, _Sea, _Clouds, _Cover, _Drift;
        CBUFFER_END

        #include "SpleefShared.hlsl"
        #include "TronOrbit.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            float EarthFbm(float3 p, int octaves)
            {
                float v = 0.0, a = 0.5, sum = 0.0;
                for (int i = 0; i < octaves; i++)
                {
                    v += a * OrbitNoise3(p);
                    sum += a;
                    p = p.zxy * 2.07 + 11.3;
                    a *= 0.5;
                }
                return v / sum;
            }

            // a crisp edge a pixel wide
            float Edge(float level, float value)
            {
                float w = max(fwidth(value), 1e-5);
                return smoothstep(level - w, level + w, value);
            }

            float CloudAt(float3 d)
            {
                float3 q = d * _Clouds + float3(_Time.y * _Drift * _Clouds, 0.0, 0.0);
                float3 bend = float3(OrbitNoise3(q * 0.7 + 3.1), OrbitNoise3(q * 0.7 + 17.7), OrbitNoise3(q * 0.7 + 29.3)) - 0.5;
                // drawn out one way: bands of weather, not a camouflage of blobs
                return EarthFbm((q + bend * 1.9) * float3(1.0, 1.5, 2.1), 4);
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float nv = saturate(dot(n, v));
                float3 d = normalize(mul((float3x3)GetWorldToObjectMatrix(), n));

                float3 q = d * _Lands + 4.7;
                float3 warp = float3(OrbitNoise3(q * 1.7 + 5.0), OrbitNoise3(q * 1.7 + 13.0), OrbitNoise3(q * 1.7 + 23.0)) - 0.5;
                float land = EarthFbm(q + warp * 0.55, 5);
                float cover = OrbitNoise3(q * 3.1 + 41.0);

                half3 colour = lerp(_Deep.rgb, _Shelf.rgb, Edge(_Sea - 0.075, land));
                colour = lerp(colour, _Shallow.rgb, Edge(_Sea - 0.022, land));
                half3 ground = lerp(_Beach.rgb, lerp(_Low.rgb, _Forest.rgb, Edge(0.5, cover)), Edge(_Sea + 0.012, land));
                ground = lerp(ground, _High.rgb, Edge(_Sea + 0.115, land + (cover - 0.5) * 0.05));
                ground = lerp(ground, _Cloud.rgb, Edge(_Sea + 0.18, land));
                float dry = Edge(_Sea, land);
                colour = lerp(colour, ground, dry);

                Light sun = GetMainLight();
                float cloud = CloudAt(d);
                // the clouds' shadow, a step away from the sun
                float3 away = normalize(mul((float3x3)GetWorldToObjectMatrix(), sun.direction));
                float under = Edge(_Cover, CloudAt(normalize(d + away * 0.012)));
                float veil = Edge(_Cover - 0.035, cloud), body = Edge(_Cover, cloud), top = Edge(_Cover + 0.07, cloud);
                colour *= 1.0 - 0.32 * under;
                colour = lerp(colour, _CloudShade.rgb, veil * 0.45);
                colour = lerp(colour, _CloudShade.rgb, body);
                colour = lerp(colour, _Cloud.rgb, top);

                float haze = pow(1.0 - nv, max(_HazePower, 0.5));
                colour = lerp(colour, _Haze.rgb, haze * 0.75);
                half smoothness = (1.0 - dry) * (1.0 - body) * 0.55 + 0.08;
                half3 emission = colour * 0.16 + _Haze.rgb * (haze * _HazeGlow);
                half3 lit = SpleefLit(input, n, v, colour, 0.0, smoothness, 1.0, emission);
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
