// everything of the Frozen Lake (NumberFloorMode.NumberIce), models from ArtSource/Maps/_build/NumberIceModels.py
// second UV x says what it is: 0 wood and stone, 0.2 snow, 0.4 needles, 0.6 lit glass, 0.8 land, 1 ice; y the light reaching it
// ice is looked into: the eye's way bends down through it to cracks and frost at two depths over dark water
// _Floor 1: a floor slab, one lake with its neighbours: cracks and snow run on from slab to slab; _Water 1: the open lake between the ice and the shore
Shader "CarParty/Frozen Lake"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        _Snow ("Snow", Color) = (0.86, 0.91, 0.97, 1)
        _SnowShade ("Snow, turned from the light", Color) = (0.5, 0.62, 0.84, 1)
        _Rock ("Rock", Color) = (0.2, 0.23, 0.3, 1)
        _IceDeep ("Ice, looking down into it", Color) = (0.02, 0.11, 0.18, 1)
        _IceBody ("Ice", Color) = (0.1, 0.34, 0.46, 1)
        _Frost ("Frost and cracks", Color) = (0.7, 0.86, 0.95, 1)
        _WaterDeep ("Water", Color) = (0.006, 0.028, 0.06, 1)
        [HDR] _Sheen ("Northern light on ice and water", Color) = (0.05, 0.22, 0.24, 1)
        _Lit ("Lamps", Float) = 3.2
        _Floor ("Floor slab", Range(0, 1)) = 0
        _Half ("Slab, middle to side (m)", Float) = 2.66
        _Water ("Open water", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Snow, _SnowShade, _Rock, _IceDeep, _IceBody, _Frost, _WaterDeep, _Sheen;
            float _Lit, _Floor, _Half, _Water;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"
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

            float HexReach(float2 p)
            {
                p = abs(p);
                return max(p.x, p.x * 0.5 + p.y * 0.8660254);
            }

            // a net of cracks: 1 on a line w wide (m), thinning out by the noise
            float Net(float2 q, float size, float w, float aa)
            {
                float d = MapCrack(q / size) * size;
                return smoothstep(w + aa, w * 0.3, d) * smoothstep(0.34, 0.6, MapNoise(q * 0.21 + 3.0));
            }

            // the lake's bed seen through the ice, q the point on it: sand and pebbles, weeds, fish crossing over them; deep water takes the colour
            half3 Bed(float2 q, float2 qFish, float px)
            {
                float show = saturate(1.3 - px * 2.2);
                float sand = MapFbm(q * 0.33 + 5.0);
                float2 stone = MapVoronoi(q * 0.85);
                float pebble = smoothstep(0.12, 0.3, stone.y) * step(0.55, stone.x);
                half3 bed = lerp(half3(0.008, 0.04, 0.085), half3(0.03, 0.13, 0.2), smoothstep(0.25, 0.75, sand));
                bed = lerp(bed, half3(0.075, 0.16, 0.22) * lerp(0.5, 1.7, frac(stone.x * 7.0)), pebble * 0.75 * show);
                float weed = smoothstep(0.55, 0.75, MapNoise(q * 0.23 + 13.0)) * smoothstep(0.45, 0.8, MapNoise(q * float2(3.2, 0.9) + float2(sin(_Time.y * 0.5 + q.y) * 0.25, 0.0)));
                bed = lerp(bed, half3(0.004, 0.06, 0.06), weed * 0.7 * show);
                // one fish to a cell, on its own slow round
                float2 cell = floor(qFish / 9.0), rnd = MapHash22(cell + 2.0);
                float turn = (rnd.y > 0.5 ? 1.0 : -1.0) * _Time.y * lerp(0.18, 0.34, rnd.x) + rnd.y * 40.0, s, c;
                sincos(turn, s, c);
                float2 to = qFish - (cell + 0.5) * 9.0 - float2(c, s) * 2.6;
                float along = dot(to, float2(-s, c)) * (rnd.y > 0.5 ? 1.0 : -1.0), across = dot(to, float2(c, s)) + 0.07 * sin(along * 5.0 - _Time.y * 6.0);
                float body = length(float2(along / 0.6, across / 0.17)), tail = max(abs(along + 0.72) / 0.2, abs(across) / max(0.04 - (along + 0.58) * 0.55, 0.01));
                float fish = (1.0 - smoothstep(0.75, 1.05, min(body, tail))) * step(0.35, rnd.x) * show;
                return lerp(bed, half3(0.004, 0.02, 0.035), fish * 0.85);
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float made = floor(input.uv2.x * 5.0 + 0.5), open = saturate(input.uv2.y);
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb;
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half3 emission = 0.0, albedo;
                float smoothness = 0.15, occlusion = lerp(0.4, 1.0, open);
                float2 g = p.xz;
                float aa = max(length(fwidth(g)), 1e-3), near_ = saturate(1.4 - aa * 6.0);
                float fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);

                if (_Water > 0.5)
                {
                    float2 a = g * 0.35 + _Time.y * float2(0.09, 0.05), b = g * 0.62 - _Time.y * float2(0.05, 0.08);
                    const float e = 0.25;
                    float h = MapNoise(a) + 0.5 * MapNoise(b);
                    float hx = MapNoise(a + float2(e * 0.35, 0)) + 0.5 * MapNoise(b + float2(e * 0.62, 0));
                    float hz = MapNoise(a + float2(0, e * 0.35)) + 0.5 * MapNoise(b + float2(0, e * 0.62));
                    n = SpleefBend(n, float3(1, 0, 0), float3(0, 0, 1), h, hx, hz, e, 0.16 * near_ + 0.03);
                    fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);
                    albedo = _WaterDeep.rgb;
                    emission = _Sheen.rgb * fresnel * (0.35 + 0.5 * MapNoise(g * 0.05 + _Time.y * 0.03));
                    smoothness = 0.92;
                }
                else if (made > 4.5)
                {
                    float2 at = g - input.pivotWS.xz;
                    float2 q = _Floor > 0.5 ? g : at + MapHash22(floor(input.pivotWS.xz * 0.37)) * 57.0;
                    float top = smoothstep(0.75, 0.95, n.y);
                    // below the surface: how far the eye's way runs aside at a depth
                    float3 down = refract(-v, n, 0.76);
                    float2 aside = down.xz / max(-down.y, 0.3) * top;
                    float high = Net(q, 2.6, 0.03, aa), mid = Net(q + aside * 0.35, 2.6, 0.09, aa), low = Net(q + aside * 0.8 + 11.0, 1.9, 0.07, aa);
                    float cloud = MapFbm((q + aside * 0.6) * 0.55);
                    half3 seen = Bed(q + aside * 3.4, q + aside * 2.1, aa);
                    // clear ice: its own milk only in veils
                    float milk = 0.04 + 0.3 * smoothstep(0.5, 0.85, cloud);
                    albedo = lerp(lerp(_IceDeep.rgb, _IceBody.rgb, 0.3), _IceBody.rgb, milk);
                    albedo = lerp(albedo * 0.35, albedo, lerp(milk, 1.0, 1.0 - top));
                    albedo = lerp(albedo, _IceBody.rgb * 1.2, low * 0.2 * top);
                    albedo = lerp(albedo, _Frost.rgb * 0.6, mid * 0.22 * top);
                    albedo = lerp(albedo, _Frost.rgb, high * 0.55 * top * near_);
                    // white bubbles frozen in, in clusters
                    float2 bq = (q + aside * 0.5) * 1.7, id = floor(bq);
                    float2 rnd = MapHash22(id + 5.0);
                    float r = 0.1 + 0.2 * rnd.y, d = length(frac(bq) - 0.5 - (rnd - 0.5) * 0.4), da = max(fwidth(d), 1e-3);
                    float bubble = step(rnd.x, 0.22) * smoothstep(r + da, r - da, d) * smoothstep(0.5, 0.65, MapNoise(q * 0.3 + 9.0)) * near_ * top;
                    albedo = lerp(albedo, _Frost.rgb * 0.8, bubble * 0.5);
                    smoothness = 0.88;
                    float covered = 0.0;
                    if (_Floor > 0.5)
                    {
                        // a thin white break between slabs, frost creeping in here and there
                        float in_ = _Half - HexReach(at);
                        float reach = 0.05 + 0.4 * smoothstep(0.35, 0.8, MapNoise(q * 0.45)) * MapNoise(q * 2.3 + 4.0);
                        float rim = smoothstep(reach + 0.05, reach * 0.4, in_) * top;
                        float dust = smoothstep(0.56, 0.74, MapFbm(q * 0.16 + 31.0)) * 0.25 * top * smoothstep(1.0, 2.0, HexReach(at));
                        float snow = max(rim, dust);
                        covered = snow;
                        albedo = lerp(albedo, _Snow.rgb, snow * 0.88);
                        smoothness = lerp(smoothness, 0.25, snow);
                        // blades and tyres have scored it
                        float score = smoothstep(0.75, 0.95, MapNoise(float2(dot(q, float2(0.8, 0.6)) * 0.16, dot(q, float2(-0.6, 0.8)) * 7.0)))
                            + smoothstep(0.78, 0.95, MapNoise(float2(dot(q, float2(-0.3, 0.95)) * 0.13, dot(q, float2(0.95, 0.3)) * 6.0)));
                        albedo = lerp(albedo, _Frost.rgb, saturate(score) * 0.12 * near_ * top);
                    }
                    // light held in the slab: its cut sides glow blue-green
                    emission = _IceBody.rgb * (1.0 - top) * 0.55 * open + _Sheen.rgb * fresnel * 0.3 * top;
                    // what comes up from the bed is light of its own here: no car's shadow falls on it
                    emission += seen * top * (1.0 - covered) * (1.0 - fresnel) * (1.0 - milk) * (1.0 - 0.6 * max(high * near_, mid * 0.4)) * 0.75;
                }
                else
                {
                    float grain = MapFbm(g * 0.6 + p.y * 0.31);
                    half3 white = lerp(_SnowShade.rgb, _Snow.rgb, saturate(0.35 + 0.75 * n.y + 0.3 * (grain - 0.5)));
                    if (made > 3.5)
                    {
                        float cover = n.y + 0.22 * (MapFbm(g * 0.045) - 0.5) + 0.12 * (MapNoise(g * 0.3) - 0.5);
                        float snow = smoothstep(0.62, 0.7, cover);
                        half3 rock = _Rock.rgb * lerp(0.75, 1.3, MapFbm(float2(dot(g, float2(0.7, 0.7)) * 0.05, p.y * 0.16)));
                        albedo = lerp(rock, white, snow);
                        // drifts by the lake, and a glitter on them
                        const float e = 0.4;
                        n = SpleefBend(n, float3(1, 0, 0), float3(0, 0, 1), MapFbm(g * 0.16), MapFbm((g + float2(e, 0)) * 0.16), MapFbm((g + float2(0, e)) * 0.16), e, 1.4 * snow * near_);
                        float2 s = floor(g * 9.0);
                        emission = snow * step(0.992, MapHash21(s)) * step(0.55, MapHash21(s + floor(v.xz * 24.0))) * saturate(near_ * 2.0 - 1.0) * half3(0.55, 0.7, 0.9);
                    }
                    else if (made > 2.5)
                    {
                        albedo = paint;
                        emission = paint * _Lit;
                    }
                    else if (made > 1.5)
                    {
                        float snow = smoothstep(0.5, 0.62, n.y * open + 0.35 * (MapNoise(g * 1.9 + p.y) - 0.5));
                        albedo = lerp(paint * lerp(0.45, 1.0, open), white, snow);
                    }
                    else if (made > 0.5) albedo = white;
                    else
                    {
                        float snow = smoothstep(0.8, 0.9, n.y + 0.2 * (grain - 0.5));
                        albedo = lerp(paint * lerp(0.8, 1.15, MapNoise(float2(p.y * 6.0, dot(g, 1.0) * 0.6))), white, snow * 0.92);
                    }
                }
                half3 colour = SpleefLit(input, n, v, albedo, 0.0, smoothness, occlusion, emission);
                return half4(colour, 1);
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
