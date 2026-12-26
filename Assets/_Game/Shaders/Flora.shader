// every tree, bush, palm, fern, hedge and tuft of the generated maps: leaf cards cut from one sheet (Art/Flora/Textures,
// drawn by ArtSource/Flora). The sheet holds shade, tone, gloss and cutout, never colour: the greens are the material's.
// Vertex colour: r light reaching this deep into the crown, g the card's own tone, b what it is (0 leaf, 0.5 flower, 1 wood).
// The normals are the crown's, so a crown is lit as one round mass and the leaves only ripple it. Sways as Map Foliage does
Shader "CarParty/Flora"
{
    Properties
    {
        [NoScaleOffset] _MaskMap ("Shade, tone, gloss, cutout", 2D) = "white" {}
        [NoScaleOffset] _NormalMap ("Leaf normals", 2D) = "bump" {}
        [MainColor] _BaseColor ("Leaf in the light", Color) = (0.5, 0.72, 0.2, 1)
        _DeepColor ("Leaf in the shade", Color) = (0.1, 0.3, 0.12, 1)
        _WoodColor ("Bark", Color) = (0.42, 0.29, 0.19, 1)
        _BloomColor ("Flower", Color) = (0.95, 0.5, 0.68, 1)
        _Vary ("Plants differ", Range(0, 1)) = 0.5
        _Cutoff ("Cutoff", Range(0, 1)) = 0.4
        _Relief ("Leaf relief", Range(0, 2)) = 0.8
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Sway ("Sway", Range(0, 2)) = 1
        _Backlight ("Light through the leaves", Range(0, 1)) = 0.3
        _Inward ("Shadow starts this deep (m)", Range(0, 3)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _DeepColor, _WoodColor, _BloomColor;
            float _Vary, _Cutoff, _Relief, _Smoothness, _Sway, _Backlight, _Inward;
        CBUFFER_END

        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        #include "RaceShared.hlsl"

        float _MapWind;

        // metres of lean at the top of a 9 m tree in a full gust; Map Foliage's own sway, and the leaves (not the wood) flutter
        #define FLORA_LEAN 0.35

        float3 FloraSway(float3 positionWS, float3 positionOS, float wood)
        {
            float amount = _MapWind * _Sway;
            if (amount <= 0.0) return positionWS;
            float4x4 m = GetObjectToWorldMatrix();
            float3 pivot = m._m03_m13_m23;
            float h = max(positionOS.y * length(m._m01_m11_m21), 0.0);
            float bend = pow(saturate(h / 9.0), 1.5) * FLORA_LEAN * amount;
            float t = _Time.y;
            float phase = dot(pivot.xz, float2(0.071, 0.053)) + dot(positionWS.xz, float2(0.02, 0.015));
            float gust = 0.55 + 0.45 * sin(t * 0.9 + phase) * sin(t * 0.37 + phase * 1.3);
            float wave = sin(t * 1.7 + phase * 2.1);
            positionWS.xz += float2(0.8, 0.6) * bend * (gust + wave * 0.2);
            positionWS.y -= bend * 0.12 * gust;
            float flutter = sin(t * 5.1 + dot(positionWS, float3(1.9, 2.7, 1.3))) * 0.03 * saturate(h / 2.0) * amount * (1.0 - wood);
            return positionWS + flutter * float3(0.6, 1.0, 0.4);
        }

        struct FloraAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 colour : COLOR;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct FloraVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 uvFog : TEXCOORD2;
            half4 colour : TEXCOORD3;       // a: this plant's own hue
        };

        FloraVaryings FloraVert(FloraAttributes input)
        {
            FloraVaryings o;
            UNITY_SETUP_INSTANCE_ID(input);
            o.positionWS = FloraSway(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz, input.colour.b);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
            o.colour = half4(input.colour.rgb, MapHash21(floor(GetObjectToWorldMatrix()._m03_m23 * 4.0) + 0.5));
            return o;
        }

        half4 FloraMask(float2 uv, half wood)
        {
            half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
            clip((wood > 0.75 ? 1.0 : mask.a) - _Cutoff);
            return mask;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FloraVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            // the sheet's relief about the crown's normal, from how the picture lies on screen (no tangents in the mesh)
            float3 Relief(float3 n, float3 p, float2 uv, half amount)
            {
                half3 t = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv));
                float3 dpx = ddx(p), dpy = ddy(p);
                float2 dux = ddx(uv), duy = ddy(uv);
                float3 across = dpx * duy.y - dpy * dux.y, up = dpy * dux.x - dpx * duy.x;
                float flip = dux.x * duy.y - dux.y * duy.x < 0.0 ? -1.0 : 1.0;
                across *= flip * rsqrt(max(dot(across, across), 1e-20));
                up *= flip * rsqrt(max(dot(up, up), 1e-20));
                return normalize(n + (across * t.x + up * t.y) * amount);
            }

            half4 Frag(FloraVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float2 uv = input.uvFog.xy;
                half4 mask = FloraMask(uv, input.colour.b);
                float3 p = input.positionWS;
                half wood = max(step(0.75, input.colour.b), smoothstep(0.85, 0.92, mask.g));
                half bloom = step(0.25, input.colour.b) * (1.0 - step(0.75, input.colour.b));
                half deep = input.colour.r;

                // shade first, colour from it: the light leaf and the deep one, each leaf and each plant leaning a little its own way
                half shade = saturate(mask.r * 1.15) * (0.35 + 0.65 * deep);
                half3 leaf = lerp(_DeepColor.rgb, _BaseColor.rgb, saturate(shade * 1.25));
                half own = ((mask.g - 0.5) * 0.5 + (input.colour.g - 0.5) * 0.4 + (input.colour.a - 0.5) * 1.2) * _Vary;
                leaf *= 1.0 + own * half3(0.42, 0.14, -0.1);
                half3 bark = _WoodColor.rgb * (0.35 + 1.15 * mask.r) * (0.9 + 0.2 * input.colour.a);
                half3 petal = _BloomColor.rgb * (0.45 + 0.75 * mask.r);
                half3 albedo = lerp(lerp(leaf, petal, bloom), bark, wood);

                float3 n = Relief(normalize(input.normalWS), p, uv, _Relief);
                float3 view = GetWorldSpaceNormalizeViewDir(p);
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                // looked up a little towards the sun, or every card would lie in its neighbour's shadow
                inputData.shadowCoord = TransformWorldToShadowCoord(p + _MainLightPosition.xyz * _Inward * (1.0 - wood));
                inputData.fogCoord = input.uvFog.z;
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.smoothness = mask.b * _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 0.4 + 0.6 * deep;
                surface.alpha = 1;
                half3 colour = UniversalFragmentPBR(inputData, surface).rgb;
                // sun through the leaves: on the side away from it, strongest looking into it
                Light sun = GetMainLight(inputData.shadowCoord, p, inputData.shadowMask);
                half away = saturate(0.35 - dot(normalize(input.normalWS), sun.direction)) * 0.6;
                half into = pow(saturate(dot(-view, sun.direction)), 4.0) * 0.8;
                colour += leaf * half3(1.1, 1.0, 0.45) * sun.color * ((away + into) * (0.4 + 0.6 * sun.shadowAttenuation) * deep * _Backlight * (1.0 - wood));
                return half4(MixFog(colour, input.uvFog.z), 1);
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            FloraVaryings ShadowVert(FloraAttributes input)
            {
                FloraVaryings o = FloraVert(input);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 toLight = normalize(_LightPosition - o.positionWS);
                #else
                    float3 toLight = _LightDirection;
                #endif
                // cards face every way: pushed from the light, not along a normal that is not theirs
                float4 c = TransformWorldToHClip(ApplyShadowBias(o.positionWS, toLight, toLight));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = c;
                return o;
            }

            half4 ShadowFrag(FloraVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                FloraMask(input.uvFog.xy, input.colour.b);
                return 0;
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
            #pragma vertex FloraVert
            #pragma fragment DepthFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            half DepthFrag(FloraVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                FloraMask(input.uvFog.xy, input.colour.b);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex FloraVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 NormalsFrag(FloraVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                FloraMask(input.uvFog.xy, input.colour.b);
                float3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
