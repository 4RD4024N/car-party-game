// the glacier's walls (LavaTrackRoad): old blue ice that is looked into. Veins and bubbles lie under its face and slide behind it as the camera goes by,
// years of dirt lie in it as bands, melt water runs down it, snow lies on its ledges and the lava shines up through its foot
// vertex colour: its shade, alpha: heat by the streams
Shader "CarParty/Lava Ice"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Deep ("Deep in it", Color) = (0.03, 0.2, 0.42, 1)
        _Clear ("Light coming back out", Color) = (0.1, 0.52, 0.72, 1)
        _Vein ("Veins and bubbles", Color) = (0.78, 0.93, 1, 1)
        _Snow ("Snow", Color) = (0.86, 0.92, 0.98, 1)
        [HDR] _HeatColor ("Lava behind it", Color) = (1.1, 0.2, 0.012, 1)
        _HeatHeight ("Heat climbs over the lava (m)", Float) = 4.5
        _LavaY ("Lava's height (world)", Float) = -10000
        _Axis ("The map's middle (world)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Deep, _Clear, _Vein, _Snow, _HeatColor;
            float4 _Axis;
            float _HeatHeight, _LavaY;
        CBUFFER_END

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        #include "Assets/_Game/Shaders/MapSets.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 normalFog : TEXCOORD1;
                half4 color : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
                o.color = input.color;
                return o;
            }

            // the splits running through it, seen edge on: straight and sharp, wider here and gone there; wide: a pixel, in the same units
            half Veins(float2 p, float wide)
            {
                float there = CalderaNoise(p * 0.8 + 61.0);
                p += (float2(CalderaNoise(p * 4.0 + 3.1), CalderaNoise(p * 4.0 + 41.7)) - 0.5) * 0.07;
                float2 i = floor(p), f = frac(p);
                float nearest = 8.0, second = 8.0;
                float2 a = 0, b = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = float2(x, y);
                    float2 to = cell + CalderaHash2(CalderaCell(i + cell)) - f;
                    float d = dot(to, to);
                    if (d < nearest) { second = nearest; b = a; nearest = d; a = to; }
                    else if (d < second) { second = d; b = to; }
                }
                // how far to the line between the two, the same all along it
                float gap = dot((a + b) * 0.5, normalize(b - a + 1e-4));
                half room = smoothstep(0.38, 0.62, there);
                // a white face of broken ice leans away from one side of each split
                return ((1.0 - smoothstep(0.004, 0.012 + wide, gap)) + 0.45 * exp(-gap * 14.0) * step(a.x, b.x)) * room * saturate(1.3 - wide * 5.0);
            }

            // melted into shallow hollows, taller than wide
            float Face(float2 q) { return CalderaNoise(q * float2(0.55, 0.3)) * 0.6 + CalderaNoise(q * float2(1.7, 0.9) + 13.0) * 0.28 + CalderaNoise(q * float2(5.5, 3.1) + 29.0) * 0.12; }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS, place = p - _Axis.xyz;
                float3 flat3 = normalize(input.normalFog.xyz), view = GetWorldSpaceNormalizeViewDir(p);
                float3 across = cross(flat3, float3(0, 1, 0));
                across = dot(across, across) > 0.01 ? normalize(across) : float3(1, 0, 0);
                float3 up = cross(across, flat3);
                float3 span = fwidth(place);
                float fine = max(span.x, max(span.y, span.z));
                half close = saturate(1.4 - fine * 3.0);

                // the drawing runs along the world's axes, so that it goes on from one face to the next
                half turned = smoothstep(-0.12, 0.12, abs(flat3.x) - abs(flat3.z));
                float2 wall = turned > 0.5 ? float2(place.z + 61.0, place.y + place.x * 0.3) : float2(place.x, place.y + place.z * 0.3);
                float2 along = turned > 0.5 ? float2(across.z, up.z) : float2(across.x, up.x);

                float h = Face(wall);
                const float reach = 0.2;
                float2 lean = float2(Face(wall + float2(reach, 0)) - h, Face(wall + float2(0, reach)) - h) / reach * close;
                float3 way = turned > 0.5 ? float3(0, 0, 1) : float3(1, 0, 0);
                half ledge = smoothstep(0.55, 0.8, flat3.y + (h - 0.5) * 0.3);
                float3 n = normalize(flat3 - (way * lean.x + float3(0, 1, 0) * lean.y) * 0.5 * (1.0 - ledge));

                // looking into it: what lies deeper slides further
                float into = 1.0 / max(dot(view, flat3), 0.3);
                float2 slide = -float2(dot(view, across) * along.x, dot(view, up)) * into;
                float2 near2 = wall + slide * 0.5, deep2 = wall + slide * 1.8;

                half cloud = CalderaNoise(deep2 * float2(0.2, 0.13)) * 0.65 + CalderaNoise(deep2 * float2(0.55, 0.4) + 19.0) * 0.35;
                half3 albedo = lerp(_Deep.rgb, input.color.rgb * _BaseColor.rgb, 0.3 + 0.7 * smoothstep(0.25, 0.75, cloud));
                // a dirty summer now and then
                float bed = place.y * 0.21 + CalderaNoise(place.xz * 0.03) * 1.8 + (h - 0.5) * 0.2;
                half band = smoothstep(0.6, 0.68, CalderaNoise(float2(bed, 9.5)));
                half thin = smoothstep(0.64, 0.72, CalderaNoise(float2(bed * 3.7, 2.5))) * close;
                albedo = lerp(albedo, _Deep.rgb * half3(0.9, 0.8, 0.72), band * 0.5 + thin * 0.22);

                half veins = Veins(near2 * float2(0.3, 0.17) + float2(near2.y * 0.05, 3.0), fine * 0.3);
                // bubbles in drawn-out clouds, always the same way up
                half fizz = smoothstep(0.62, 0.8, CalderaNoise(near2 * float2(2.4, 0.7) + 5.0)) * smoothstep(0.52, 0.7, CalderaNoise(near2 * 0.22 + 77.0)) * close;
                half white = saturate(veins * 0.75 + fizz * 0.4);
                albedo = lerp(albedo, _Vein.rgb, white * 0.7);

                // water down it: darker, smooth, drops running
                half wet = smoothstep(0.58, 0.72, CalderaNoise(float2(wall.x * 0.7, wall.y * 0.03 + 50.0))) * (1.0 - ledge);
                half drops = smoothstep(0.6, 0.9, CalderaNoise(float2(wall.x * 4.0, wall.y * 0.75 + CalderaLoop(_Time.y * 1.5)))) * close;
                albedo *= 1.0 - 0.22 * wet;

                // snow, grainy where it is near
                half grain = CalderaNoise(place.xz * 9.0) * close;
                albedo = lerp(albedo, _Snow.rgb * (0.92 + 0.1 * grain), ledge);

                // the lava's light goes further into the ice than its heat
                half over = exp(-max(p.y - _LavaY, 0.0) / _HeatHeight);
                half lit = saturate(over * 1.2 + input.color.a * input.color.a * 0.55) * (0.3 + 0.9 * smoothstep(0.35, 0.7, cloud));
                lit = smoothstep(0.22, 0.75, lit) * (1.0 - ledge) * smoothstep(-0.35, -0.05, flat3.y);
                // orange over blue would be pink: the ice goes dark and amber round it
                albedo = lerp(albedo, half3(0.16, 0.05, 0.02), lit);
                half3 glow = _HeatColor.rgb * lit * (0.6 + 0.5 * white) * (0.9 + 0.1 * sin(_Time.y * 1.3 + place.y * 0.2));

                // sun from behind and the sky's light come back out blue, most where it is thin or seen edge on
                half behind = saturate(dot(-view, _MainLightPosition.xyz)) * 0.6 + saturate(0.35 - dot(flat3, _MainLightPosition.xyz)) * 0.45;
                half rim = pow(1.0 - saturate(dot(view, n)), 3.0);
                glow += _Clear.rgb * (1.0 - ledge) * (1.0 - lit) * (0.1 + 0.32 * cloud * behind + 0.16 * rim) * _MainLightColor.rgb;
                half smooth = lerp(lerp(0.42, 0.78, max(wet, drops * wet)), 0.15, ledge);
                float gloss = 1.0;
                MapSetOver(MAPSET_CLIFF, 0.3 * (1.0 - 0.6 * ledge), p, albedo, gloss, n);
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = smooth;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = lerp(1.0, 0.75 + 0.25 * h, close);
                surface.alpha = 1;
                surface.emission = glow;
                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.normalFog.w);
                return half4(colour.rgb, 1);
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
            #pragma vertex CalderaShadowVert
            #pragma fragment CalderaShadowFrag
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
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
