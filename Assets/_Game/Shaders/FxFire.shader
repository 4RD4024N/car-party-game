// Flame (FxKind.Fire: boost and rocket jets, burning wrecks, a blast's licks), added over the picture so it only lightens.
// The flipbook's blobs are made to burn: they swirl, flicker each to its own beat, run white-hot at the core and fall off
// steeply to their edges, and tear into tongues as they age instead of only dimming. The particle's colour picks the gas
// (orange petrol, blue nitro). Reads FxLibrary's smoke vertex streams; without the extra ones it burns without tearing.
Shader "CarParty/Fx Fire"
{
    Properties
    {
        _BaseMap ("Flipbook", 2D) = "black" {}
        [HDR] _BaseColor ("Color", Color) = (3, 3, 3, 1)
        _Tiles ("Flipbook tiles (x, y)", Vector) = (4, 4, 0, 0)
        _Core ("White-hot core", Range(0, 6)) = 2.2
        _Contrast ("Edge fall-off", Range(0, 2)) = 1
        _Flicker ("Flicker", Range(0, 1)) = 0.3
        _Erosion ("Tearing with age", Range(0, 1)) = 0.7
        _Warp ("Swirl", Range(0, 0.2)) = 0.07
        _NoiseScale ("Noise scale", Float) = 3.6
        _NoiseScroll ("Noise scroll", Float) = 1.4
        _SoftDistance ("Soft particle distance", Float) = 0.6
        _CameraFade ("Camera fade (near, far)", Vector) = (0.4, 1.6, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _Tiles, _CameraFade;
                half4 _BaseColor;
                half _Core, _Contrast, _Flicker, _Erosion, _Warp;
                float _NoiseScale, _NoiseScroll, _SoftDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;          // xy: this frame, zw: the next
                float4 blendCentre : TEXCOORD1; // x: blend to the next frame
                float2 ageRandom : TEXCOORD2;   // x: age 0..1, y: a number kept for the particle's life
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 positionWS : TEXCOORD1;  // w: fog
                half4 color : TEXCOORD2;
                half3 params : TEXCOORD3;       // x: frame blend, y: age, z: random
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.uv = input.uv;
                o.color = input.color * _BaseColor;
                o.params = half3(input.blendCentre.x, input.ageRandom.x, input.ageRandom.y);
                return o;
            }

            float2 Hash2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float2 Noise2(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float2 a = lerp(Hash2(cell), Hash2(cell + float2(1.0, 0.0)), f.x);
                float2 b = lerp(Hash2(cell + float2(0.0, 1.0)), Hash2(cell + float2(1.0, 1.0)), f.x);
                return lerp(a, b, f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS.xyz;
                half age = saturate(i.params.y);
                float seed = i.params.z * 37.0;

                float2 tiles = max(_Tiles.xy, 1.0);
                float2 uvDx = ddx(i.uv.xy), uvDy = ddy(i.uv.xy);
                float2 cellA = i.uv.xy * tiles, cellB = i.uv.zw * tiles;
                float2 local = frac(cellA);

                // the noise rushes up through the flame, faster than the flame itself moves
                float2 q = local * _NoiseScale + seed + float2(0.0, -_Time.y * _NoiseScroll);
                float2 swirl = Noise2(q) + 0.5 * Noise2(q * 2.2 + 5.1) - 0.75;
                float tear = Noise2(q * 1.8 + 9.0).x;

                // kept inside the tile, so the swirl never pulls in the neighbouring frame
                float2 warped = clamp(local + swirl * _Warp * (0.5 + age), 0.004, 0.996);
                half3 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (floor(cellA) + warped) / tiles, uvDx, uvDy).rgb;
                half3 next = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (floor(cellB) + warped) / tiles, uvDx, uvDy).rgb;
                tex = lerp(tex, next, i.params.x);
                half heat = max(tex.r, max(tex.g, tex.b));

                // tearing: the faint parts go first, so an old flame is a few bright tongues
                half erode = _Erosion * smoothstep(0.15, 1.0, age);
                half left = saturate((heat - tear * erode * 0.6) / 0.2 + (1.0 - erode));

                // steeper to the edge than the picture, white past the gas colour at the core
                half3 gas = i.color.rgb;
                half peak = max(gas.r, max(gas.g, gas.b));
                half3 rgb = tex * gas * lerp(1.0, 0.45 + 1.3 * heat, _Contrast);
                rgb += heat * heat * heat * peak * _Core * lerp(gas / max(peak, 1e-4), half3(1.0, 1.0, 1.0), 0.7);
                rgb *= left * (1.0 - _Flicker * (0.5 - Noise2(float2(_Time.y * 11.0 + seed, seed)).x));

                // melts into what it touches, and thins out right in front of the camera
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float sceneZ = unity_OrthoParams.w == 0.0 ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                float thisZ = LinearEyeDepth(positionWS, GetWorldToViewMatrix());
                float soft = saturate((sceneZ - thisZ) / max(_SoftDistance, 0.001));
                float near = saturate((thisZ - _CameraFade.x) / max(_CameraFade.y - _CameraFade.x, 0.001));

                half alpha = saturate(i.color.a * soft * near);
                // added light: fog can only take it away
                rgb *= saturate(ComputeFogIntensity(i.positionWS.w));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
