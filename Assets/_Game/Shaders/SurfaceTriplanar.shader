// The game's flat colours with a material on them: asphalt, grass, brick, painted metal... (Art/Surfaces, built into
// texture arrays by SurfaceSetup). Projected in metres from the three axes (triplanar) - the models' UVs only point at
// a palette cell, so they cannot carry a texture. Which surface: the palette cell's (_SurfaceIds, for the shared palette
// material) or the material's own (_SurfaceIndex, for a colour the code builds an arena with). A surface is drawn as
// its own colour (use 0) or as a grey detail times the flat colour (use 1: the paint stays the paint).
// On top of that, for every colour (textured or not): its finish - matte, gloss, metal, chrome, glass, rubber, satin -
// from the palette cell (_SurfaceIds' blue) or the material (_Finish), and a shared weathering layer in metres: a slow
// tone drift, dust settling on what faces up, streaks running down walls (_Weathering 0 turns it off).
Shader "CarParty/Surface Triplanar"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _BaseMap("Palette", 2D) = "white" {}
        _Metallic("Metallic (no surface)", Range(0,1)) = 0
        _Smoothness("Smoothness (no surface)", Range(0,1)) = .15
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _SurfaceIndex("Surface (-1: the palette cell's)", Float) = -1
        _SurfaceUse("Surface use (0 its colour, 1 detail)", Float) = 1
        _SurfaceStrength("Surface strength", Range(0,1)) = 1
        _NormalStrength("Relief strength", Range(0,3)) = 1.5
        _DetailContrast("Detail contrast (over the flat colour)", Range(0,6)) = 3
        _BaseContrast("Own colour contrast", Range(0,3)) = 1.6
        _TileBreak("Break up the tiling (0 off)", Range(0,1)) = 1
        _MacroShade("Slow shade over many tiles", Range(0,0.5)) = 0.16
        _SurfaceObjectSpace("Follow the object (moving objects)", Float) = 0
        _Finish("Finish (-1: the palette cell's; 0 matte 1 gloss 2 metal 3 chrome 4 glass 5 rubber 6 satin)", Float) = -1
        _Weathering("Weathering (tone drift, dust, streaks)", Range(0,2)) = 1
        [NoScaleOffset] _SurfaceIds("Palette cell surfaces", 2D) = "black" {}
        [NoScaleOffset] _SurfaceParams("Surface scales", 2D) = "black" {}
        [NoScaleOffset] _SurfaceAlbedo("Surface colour", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceDetail("Surface detail", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceNormal("Surface relief", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceMask("Surface metallic / smoothness", 2DArray) = "" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SurfaceIds);
        TEXTURE2D(_SurfaceParams);
        TEXTURE2D_ARRAY(_SurfaceAlbedo); SAMPLER(sampler_SurfaceAlbedo);
        TEXTURE2D_ARRAY(_SurfaceDetail);
        TEXTURE2D_ARRAY(_SurfaceNormal);
        TEXTURE2D_ARRAY(_SurfaceMask);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor;
            float _Metallic, _Smoothness, _SurfaceIndex, _SurfaceUse, _SurfaceStrength, _NormalStrength, _SurfaceObjectSpace;
            float _DetailContrast, _BaseContrast, _TileBreak, _MacroShade;
            float _Finish, _Weathering;
        CBUFFER_END

        struct SurfaceResult { half3 albedo; half metallic; half smoothness; float3 normalWS; };

        // A smooth value noise (0 .. 1) on a plane: which variant of a surface a spot shows, and its slow shade.
        float SurfaceHash(float2 p)
        {
            float3 q = frac(p.xyx * .1031);
            q += dot(q, q.yzx + 33.33);
            return frac((q.x + q.y) * q.z);
        }

        float SurfaceNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f);
            return lerp(lerp(SurfaceHash(i), SurfaceHash(i + float2(1, 0)), u.x),
                        lerp(SurfaceHash(i + float2(0, 1)), SurfaceHash(i + float2(1, 1)), u.x), u.y);
        }

        // One read of the maps at uv: colour (its own, or the detail times the flat colour), metallic/smoothness, and
        // the relief (x along u, y along v). The gradients are the unshifted uv's, so a variant's offset never jumps the
        // mip level (no seam where two variants meet).
        void TapAt(float2 uv, float2 dx, float2 dy, float index, bool asDetail, half3 flat, out half3 color, out half4 m, out half2 n)
        {
            // The maps were made calm (a detail of ±6%): drawn stronger here, around their own average so the flat
            // colour (or the surface's own colour) stays what it was.
            if (asDetail)
            {
                half d = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceDetail, sampler_SurfaceAlbedo, uv, index, dx, dy).r;
                color = flat * max(0, 1 + (d - .5) * 2 * _DetailContrast);
            }
            else
            {
                half3 own = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceAlbedo, sampler_SurfaceAlbedo, uv, index, dx, dy).rgb;
                half3 average = SAMPLE_TEXTURE2D_ARRAY_LOD(_SurfaceAlbedo, sampler_SurfaceAlbedo, uv, index, 10).rgb;
                color = max(0, average + (own - average) * _BaseContrast);
            }
            m = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceMask, sampler_SurfaceAlbedo, uv, index, dx, dy);
            n = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceNormal, sampler_SurfaceAlbedo, uv, index, dx, dy).rg * 2 - 1;
        }

        // One projection's taps, the tiling broken up: every few tiles the spot shows the surface shifted another way,
        // two of those shifts blended softly where they meet, so the same crack or stain never lines up tile after tile
        // (Quilez's "texture repetition"). Not on a surface with a pattern to keep in line (bricks, planks: vary off).
        void Tap(float2 uv, float2 dx, float2 dy, float index, bool asDetail, bool vary, half3 flat, out half3 color, out half2 ms, out half3 tn)
        {
            float blend = 0;
            float2 offA = 0, offB = 0;
            if (vary)
            {
                float k = SurfaceNoise(uv * .27) * 7;
                float i = floor(k);
                blend = frac(k);
                offA = sin(float2(3, 7) * i);
                offB = sin(float2(3, 7) * (i + 1));
            }
            half4 m; half2 n;
            TapAt(uv + offA, dx, dy, index, asDetail, flat, color, m, n);
            if (vary)
            {
                half3 colorB; half4 mB; half2 nB;
                TapAt(uv + offB, dx, dy, index, asDetail, flat, colorB, mB, nB);
                // The seam follows the pictures a little (the darker one wins at the edge), not a soft straight wipe.
                float t = smoothstep(.2, .8, blend - .1 * dot(color - colorB, half3(1, 1, 1)));
                color = lerp(color, colorB, t);
                m = lerp(m, mB, t);
                n = lerp(n, nB, t);
            }
            ms = half2(m.r, m.a);
            n *= _NormalStrength * _SurfaceStrength;
            tn = half3(n, sqrt(saturate(1 - dot(n, n))));
        }

        // A finish's metallic (x) and smoothness (y): 1 gloss paint, 2 metal, 3 chrome, 4 glass, 5 rubber, 6 satin.
        float2 FinishOf(float finish)
        {
            if (finish < 1.5) return float2(0, .68);
            if (finish < 2.5) return float2(.62, .5);
            if (finish < 3.5) return float2(.85, .76);
            if (finish < 4.5) return float2(.05, .92);
            if (finish < 5.5) return float2(0, .1);
            return float2(0, .45);
        }

        // What every colour gets, textured or not: its finish, then the weathering - all in metres, in the world (or
        // along the object's axes for a moving one), so neighbouring pieces carry on without a seam.
        void FinishAndWeather(inout SurfaceResult r, float finish, float3 positionWS, float3 normalWS)
        {
            if (finish > .5)
            {
                float2 f = FinishOf(finish);
                // The surface's own variation (scuffs in its mask) kept a little on top of the finish.
                r.smoothness = saturate(f.y + (r.smoothness - _Smoothness) * .35);
                r.metallic = lerp(r.metallic, f.x, .9);
            }
            if (_Weathering <= 0) return;
            float3 p = positionWS, n = normalWS;
            if (_SurfaceObjectSpace > .5)
            {
                float3 d = positionWS - UNITY_MATRIX_M._m03_m13_m23;
                float3 ax = normalize(UNITY_MATRIX_M._m00_m10_m20), ay = normalize(UNITY_MATRIX_M._m01_m11_m21), az = normalize(UNITY_MATRIX_M._m02_m12_m22);
                p = float3(dot(d, ax), dot(d, ay), dot(d, az));
                n = float3(dot(normalWS, ax), dot(normalWS, ay), dot(normalWS, az));
            }
            // Glass and chrome stay clean; rubber and metal take it half.
            float k = _Weathering * (finish > 2.5 && finish < 4.5 ? .25 : (finish > 1.5 && finish < 5.5 ? .6 : 1));
            // A slow drift of tone over a few metres and a finer one over less: no face is one even colour.
            float2 slant = float2(p.x + p.y * .31, p.z - p.y * .47);
            float tone = SurfaceNoise(slant * .29) * .62 + SurfaceNoise(slant * 1.37 + 9.1) * .38;
            half shade = 1 + (tone - .5) * .16 * k;
            // Dust and grime settled on what faces up, in patches.
            float up = saturate(n.y * 1.4 - .3);
            float dust = smoothstep(.5, .86, SurfaceNoise(p.xz * .17 + 31.7) * .7 + SurfaceNoise(p.xz * .93) * .3);
            shade *= 1 - dust * up * .13 * k;
            // Streaks down the walls: a noise long in the height, short along the wall, darker toward their foot.
            float side = saturate(1 - abs(n.y) * 1.6);
            float along = p.x * n.z - p.z * n.x;
            float streak = smoothstep(.58, .92, SurfaceNoise(float2(along * 1.9, p.y * .09 + along * .05)));
            float foot = saturate(1 - frac(p.y * .21 + SurfaceNoise(float2(along * .3, 3.3))) * 1.2);
            shade *= 1 - streak * side * (.05 + .07 * foot) * k;
            r.albedo *= shade;
            r.smoothness = saturate(r.smoothness * (1 - dust * up * .45 * k) * (1 - streak * side * .2 * k));
        }

        SurfaceResult SampleSurfaceOnly(float2 uv, float3 positionWS, float3 normalWS)
        {
            SurfaceResult r;
            half3 flat = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _BaseColor).rgb;
            r.albedo = flat; r.metallic = _Metallic; r.smoothness = _Smoothness; r.normalWS = normalWS;

            float index; bool asDetail;
            if (_SurfaceIndex >= 0) { index = _SurfaceIndex; asDetail = _SurfaceUse > .5; }
            else
            {
                int2 cell = clamp((int2)floor(frac(uv) * 16), 0, 15);
                float4 id = LOAD_TEXTURE2D(_SurfaceIds, cell);
                index = round(id.r * 255) - 1;
                asDetail = id.g > .5;
            }
            if (index < 0 || _SurfaceStrength <= 0) return r;
            float4 set = LOAD_TEXTURE2D(_SurfaceParams, int2((int)index, 0));
            float scale = set.r;
            bool vary = set.g > .5 && _TileBreak > .5; // the surface's pattern may shift (not bricks or planks)

            // In the world (still things: a floor of many pieces meets without a seam), or along the object's own axes
            // (moving things: the surface goes with them).
            float3 ax = float3(1,0,0), ay = float3(0,1,0), az = float3(0,0,1);
            float3 p = positionWS, n = normalWS;
            if (_SurfaceObjectSpace > .5)
            {
                ax = normalize(UNITY_MATRIX_M._m00_m10_m20);
                ay = normalize(UNITY_MATRIX_M._m01_m11_m21);
                az = normalize(UNITY_MATRIX_M._m02_m12_m22);
                float3 d = positionWS - UNITY_MATRIX_M._m03_m13_m23;
                p = float3(dot(d, ax), dot(d, ay), dot(d, az));
                n = float3(dot(normalWS, ax), dot(normalWS, ay), dot(normalWS, az));
            }
            p *= scale;
            float3 w = pow(abs(n), 4);
            w /= max(w.x + w.y + w.z, 1e-5);
            float3 s = float3(n.x < 0 ? -1 : 1, n.y < 0 ? -1 : 1, n.z < 0 ? -1 : 1);

            // Walls read upright (v up, the bricks' rows level), mirrored on the far side so they never read backwards.
            // The three projections' coordinates and their gradients first, out of any branch.
            float2 uvX = float2(p.z * s.x, p.y), uvY = float2(p.x * s.y, p.z), uvZ = float2(-p.x * s.z, p.y);
            float2 dxX = ddx(uvX), dyX = ddy(uvX), dxY = ddx(uvY), dyY = ddy(uvY), dxZ = ddx(uvZ), dyZ = ddy(uvZ);
            half3 color = 0, tnSum = 0; half2 ms = 0;
            half3 c; half2 m; half3 t;
            if (w.x > .01)
            {
                Tap(uvX, dxX, dyX, index, asDetail, vary, flat, c, m, t);
                color += c * w.x; ms += m * w.x;
                tnSum += half3(t.z * s.x, t.y, t.x * s.x) * w.x;
            }
            if (w.y > .01)
            {
                Tap(uvY, dxY, dyY, index, asDetail, vary, flat, c, m, t);
                color += c * w.y; ms += m * w.y;
                tnSum += half3(t.x * s.y, t.z * s.y, t.y) * w.y;
            }
            if (w.z > .01)
            {
                Tap(uvZ, dxZ, dyZ, index, asDetail, vary, flat, c, m, t);
                color += c * w.z; ms += m * w.z;
                tnSum += half3(-t.x * s.z, t.y, t.z * s.z) * w.z;
            }
            // A slow shade over many tiles (a slanted plane, so walls and floors both get it): a big floor is never
            // one even tone repeated.
            float macro = SurfaceNoise(float2(p.x + p.y * .37, p.z - p.y * .53) * .11);
            color *= 1 + (macro - .5) * 2 * _MacroShade;
            float3 frameNormal = normalize((float3)tnSum + n * 1e-4);
            float3 bumped = frameNormal.x * ax + frameNormal.y * ay + frameNormal.z * az;

            r.albedo = lerp(flat, color, _SurfaceStrength);
            r.metallic = lerp(_Metallic, ms.x, _SurfaceStrength);
            r.smoothness = lerp(_Smoothness, ms.y, _SurfaceStrength);
            r.normalWS = normalize(bumped);
            return r;
        }

        SurfaceResult SampleSurface(float2 uv, float3 positionWS, float3 normalWS)
        {
            SurfaceResult r = SampleSurfaceOnly(uv, positionWS, normalWS);
            float finish = _Finish;
            if (finish < 0 && _SurfaceIndex < 0)
            {
                int2 cell = clamp((int2)floor(frac(uv) * 16), 0, 15);
                finish = round(LOAD_TEXTURE2D(_SurfaceIds, cell).b * 255);
            }
            FinishAndWeather(r, max(finish, 0), positionWS, r.normalWS);
            return r;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            // Decals (DBuffer: car scuffs, painted marks) land on this surface too.
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 lightmapUV:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2; float fog:TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            V Vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.fog = ComputeFogFactor(p.positionCS.z);
                OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }
            half4 Frag(V v):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SurfaceResult s = SampleSurface(v.uv, v.positionWS, normalize(v.normalWS));
                float3 n = s.normalWS;
                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.bakedGI = SAMPLE_GI(v.lightmapUV, v.vertexSH, n);
                inputData.vertexLighting = VertexLighting(v.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(v.lightmapUV);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = s.albedo;
                surface.metallic = s.metallic;
                surface.smoothness = s.smoothness;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.emission = _EmissionColor.rgb;
                surface.alpha = 1;
                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(v.positionCS, surface, inputData);
                #endif
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, v.fog);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceMetaVertex
            #pragma fragment SurfaceMetaFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MA { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv0:TEXCOORD0; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; };
            struct MV { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; };
            MV SurfaceMetaVertex(MA v)
            {
                MV o;
                o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv0;
                return o;
            }
            half4 SurfaceMetaFragment(MV v):SV_Target
            {
                SurfaceResult s = SampleSurface(v.uv, v.positionWS, normalize(v.normalWS));
                MetaInput meta = (MetaInput)0;
                meta.Albedo = s.albedo * (1 - s.metallic) + s.albedo * s.metallic * .15;
                meta.Emission = _EmissionColor.rgb;
                return MetaFragment(meta);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            struct DA { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct DV { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            DV DNVert(DA v)
            {
                DV o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 DNFrag(DV v):SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * .5 + .5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    // No Fallback: with the UsePass passes above, Unity 6 then drops the whole subshader (all flat).
}
