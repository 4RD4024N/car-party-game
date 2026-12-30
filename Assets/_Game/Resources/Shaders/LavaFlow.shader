// lava running down the generated lava maps (LavaTrackRoad): plates riding on the river where it lies, ropes of melt with torn edges where it falls,
// white with heat where a fall strikes the lava under it. Unlit
// UV1: x across -1..1, y metres run. Vertex red: churned up (the foot of a fall)
Shader "CarParty/Lava Flow"
{
    Properties
    {
        _Glow ("Glow", Float) = 1
        _Scale ("Plate size (m)", Float) = 5
        _Width ("Half the river across (m)", Float) = 11
        _FallWidth ("Half a fall across (m)", Float) = 3.6
        _Flow ("River's flow (m / s)", Float) = 3
        _FallFlow ("Fall's flow (m / s)", Float) = 9
        _Torn ("How far in a fall's edges are torn", Range(0, 0.6)) = 0.34
        _LavaY ("Lava's height (world)", Float) = -10000
        _FogBlend ("Fog over the glow", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Glow, _Scale, _Width, _FallWidth, _Flow, _FallFlow, _Torn, _LavaY, _FogBlend;
        CBUFFER_END

        #include "TronCalderaShared.hlsl"
        #include "LavaRealm.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 run : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 runFog : TEXCOORD0;      // xy: across and metres run, z: fog, w: world height
            float4 normalChurn : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            float3 p = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(p);
            o.runFog = float4(input.run, ComputeFogFactor(o.positionCS.z), p.y);
            o.normalChurn = float4(TransformObjectToWorldNormal(input.normalOS), input.color.r);
            return o;
        }

        // how steeply it goes down: 1 a fall
        half Steep(Varyings input) { return 1.0 - smoothstep(0.35, 0.6, abs(normalize(input.normalChurn.xyz).y)); }

        // the fall's edge: fingers of melt, the gaps between them running down with it. Below 0 there is nothing
        float Edge(Varyings input, half steep)
        {
            float side = input.runFog.x > 0.0 ? 17.0 : 3.0, down = input.runFog.y;
            float torn = CalderaNoise(float2(side, down * 0.25 - CalderaLoop(_Time.y * _FallFlow * 0.25))) * 0.6
                + CalderaNoise(float2(side + 40.0, down * 0.75 - CalderaLoop(_Time.y * _FallFlow * 0.75))) * 0.4;
            return lerp(1.0, 1.0 - _Torn * torn - abs(input.runFog.x), steep);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                half steep = Steep(input);
                float edge = Edge(input, steep);
                clip(edge);
                float across = input.runFog.x, down = input.runFog.y;
                half heat = 0, shade = 0;

                [branch] if (steep < 0.99)
                {
                    float2 still = float2(across * _Width, down * 0.625) / max(_Scale, 0.1);
                    float2 p = still - float2(0.0, CalderaLoop(t * _Flow * 0.625 / max(_Scale, 0.1)));
                    half bank = across * across;
                    half2 lies = LavaCrust(p, still, lerp(0.72, 0.3, bank) + input.normalChurn.w * 0.6, t);
                    heat = saturate(lies.x + input.normalChurn.w * 0.3 * CalderaNoise(p * 3.0 + 2.0));
                    shade = lies.y;
                }
                [branch] if (steep > 0.01)
                {
                    float x = across * _FallWidth, run = CalderaLoop(t * _FallFlow * 0.125);
                    // it is drawn out as it drops: long ropes, thinner ones over them running faster
                    float sway = (CalderaNoise(float2(x * 0.3 + 5.0, down * 0.125 - run)) - 0.5) * 1.6;
                    half ropes = CalderaNoise(float2((x + sway) * 1.3, down * 0.125 - run));
                    half threads = CalderaNoise(float2((x + sway * 0.7) * 3.6 + 9.0, down * 0.25 - run * 3.0));
                    half skin = CalderaNoise(float2((x + sway) * 1.9 + 31.0, down * 0.5 - run * 4.0));
                    half falls = 0.38 + 0.36 * ropes + 0.42 * (threads - 0.4);
                    // rags of crust carried down, cold and dark at the edges
                    falls = lerp(falls, 0.16, smoothstep(0.66, 0.78, skin) * 0.8);
                    falls *= lerp(0.55, 1.0, smoothstep(0.0, 0.3, edge));
                    // struck white at the foot
                    half foot = exp(-max(input.runFog.w - _LavaY, 0.0) * 0.35);
                    falls += 0.34 * foot * (0.5 + threads);
                    heat = lerp(heat, saturate(falls), steep);
                    shade *= 1.0 - steep;
                }
                half3 colour = LavaHeat(heat) * _Glow + half3(0.03, 0.02, 0.019) * shade;
                colour = lerp(colour, MixFog(colour, input.runFog.z), _FogBlend);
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
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Varyings input) : SV_Target
            {
                clip(Edge(input, Steep(input)));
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
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Varyings input) : SV_Target
            {
                clip(Edge(input, Steep(input)));
                float3 n = normalize(input.normalChurn.xyz);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
