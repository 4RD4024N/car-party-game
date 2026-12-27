// water flung off by wheels and splashes: clear strands drawn out along their way that neck and part into drops with age, lit by the
// sun and sky. Streams: TEXCOORD0.xy uv, .z age (0..1), .w random,
// TEXCOORD1.xyz middle, .w and TEXCOORD2.xy velocity, .z size: the card is laid here along the way it moves as the camera sees it
// (_FxCameraVelocity, set by CarFx), so beside a car at speed the drops go up and out, not forward with it.
// _PLUME: the whitewater round them instead, on plain billboards
Shader "CarParty/Fx Water Spray"
{
    Properties
    {
        _Tint ("Water", Color) = (0.42, 0.7, 0.8, 1)
        _Foam ("Whitewater", Color) = (0.95, 0.98, 1, 1)
        [Toggle(_PLUME)] _Plume ("Whitewater, not strands", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _PLUME
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "FxWaterLook.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Foam;
                float _Plume;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                float4 middleVelocity : TEXCOORD1;
                float3 velocitySize : TEXCOORD2;
            };

            float4 _FxCameraVelocity;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                half3 sun : TEXCOORD1;
                half3 sky : TEXCOORD2;
                half3 ground : TEXCOORD3;
                float2 fogDepth : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                #if !defined(_PLUME)
                float3 middle = input.middleVelocity.xyz, toward = GetWorldSpaceNormalizeViewDir(middle);
                float3 way = float3(input.middleVelocity.w, input.velocitySize.xy) - _FxCameraVelocity.xyz;
                way -= toward * dot(way, toward);
                float pace = length(way), size = input.velocitySize.z;
                way = pace > 0.05 ? way / pace : normalize(cross(toward, float3(0.0, 0.0, 1.0)) + 1e-4);
                float reach = size * (1.0 + min(pace * 0.16, 1.5));
                float2 corner = input.uvAgeSeed.xy - 0.5;
                positionWS = middle + way * (corner.x * reach) + cross(toward, way) * (corner.y * size);
                #endif
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = input.color;
                o.uvAgeSeed = input.uvAgeSeed;
                // the maps' suns are bright: kept near white so the spray never glows
                o.sun = min(GetMainLight().color, half3(1.15, 1.12, 1.05));
                o.sky = SampleSH(half3(0, 1, 0));
                o.ground = SampleSH(half3(0, -1, 0));
                o.fogDepth = float2(ComputeFogFactor(o.positionCS.z), -TransformWorldToView(positionWS).z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = saturate(input.uvAgeSeed.z), seed = input.uvAgeSeed.w * 37.0;
                float2 p = input.uvAgeSeed.xy * 2.0 - 1.0;
                // the card's own axes on the screen (y up), and how far it is drawn out
                float2 along = float2(ddx(p.x), ddy(p.x)), across = float2(ddx(p.y), ddy(p.y));
                #if UNITY_UV_STARTS_AT_TOP
                along.y = -along.y;
                across.y = -across.y;
                #endif
                float2 lengths = max(float2(length(along), length(across)), 1e-6);
                along /= lengths.x;
                across /= lengths.y;
                float aspect = clamp(lengths.y / lengths.x, 1.0, 8.0);

                float3 n;
                float thick, foam, cover;
                #if defined(_PLUME)
                float specks;
                cover = WaterBurst(p, age, seed, n, specks) * 0.72;
                cover = max(cover, specks * 0.9);
                thick = 0.3;
                foam = lerp(1.0, 0.65, specks);
                // no hard line where a card stands in the car or the bed, nor one filling the picture
                float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                cover *= saturate((behind - input.fogDepth.y) / 0.35) * saturate((input.fogDepth.y - 0.8) / 1.5);
                #else
                cover = WaterStrands(p, age, seed, aspect, n, thick, foam);
                #endif
                cover *= input.color.a;
                if (cover < 0.01) discard;

                float3 seen = normalize(float3(along * n.x + across * n.y, n.z));
                float3 sun = TransformWorldToViewDir(GetMainLight().direction), up = TransformWorldToViewDir(float3(0, 1, 0));
                float4 water = WaterLit(seen, float3(0, 0, 1), sun, up, input.sun, input.sky, input.ground, _Tint.rgb, _Foam.rgb, thick, foam, cover);
                // fog on a premultiplied colour: only as much of it as covers
                water.rgb = MixFogColor(water.rgb, unity_FogColor.rgb * water.a, input.fogDepth.x);
                return half4(water);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
