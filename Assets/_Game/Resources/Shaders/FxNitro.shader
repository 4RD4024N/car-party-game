// car's nitro flame (CarFx draws it at each tail pipe). Adds light
// mesh: four nested tubes along +Z; TEXCOORD0 x round the tube, y 0 pipe to 1 tip, z tube 0.25 innermost to 1
// the shader shapes them so the flame is full from any side, not a skin
// white-hot heart with shock diamonds, gas colour round it, tail-colour tongues at the end
// _Bend whips it sideways in a slide, _Kick jumps it when lit; _Strength 0..1
Shader "CarParty/Fx Nitro"
{
    Properties
    {
        [HDR] _Color ("Gas colour", Color) = (0.2, 0.55, 2.6, 1)
        [HDR] _TailColor ("Tail colour", Color) = (2.4, 0.6, 0.15, 1)
        [HDR] _HotColor ("Heart", Color) = (2.1, 2.2, 2.5, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _Kick ("Lighting up", Range(0, 1)) = 0
        _Length ("Length (m)", Float) = 1.5
        _Width ("Width (m)", Float) = 0.115
        _Ragged ("Ragged skin", Range(0, 1.5)) = 0.6
        _Sway ("Tail sway (m)", Range(0, 0.5)) = 0.12
        _Flow ("Flow speed", Float) = 11
        _Diamonds ("Shock diamonds", Float) = 3.5
        _Brightness ("Brightness", Range(0, 2)) = 0.34
        _Bend ("Sideways whip (xy)", Vector) = (0, 0, 0, 0)
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _TailColor, _HotColor;
                float4 _Bend;
                float _Strength, _Kick, _Length, _Width, _Ragged, _Sway, _Flow, _Diamonds, _Brightness, _Seed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 uvShell : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvShellFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 ringShiver : TEXCOORD3;   // xy: way round the tube, z: whole-flame shiver, w: shock diamond phase
                float eyeDepth : TEXCOORD4;
            };

            static const float SoftDepth = 0.12; // m: the flame thins out over this much before it meets a surface

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), f.x),
                    lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float along = input.uvShell.y, shell = input.uvShell.z;
                float t = _Time.y;
                // round the tube on a circle: no seam
                float turn = input.uvShell.x * 6.2832;
                float2 ring = float2(cos(turn), sin(turn));
                float burn = saturate(_Strength);

                float len = _Length * (0.35 + 0.65 * burn + 0.45 * _Kick) * lerp(0.72, 1.0, shell)
                    * (0.93 + 0.07 * Noise(float2(t * 29.0, _Seed * 17.0)));
                float open = lerp(0.6, 1.0, smoothstep(0.0, 0.16, along));
                float taper = pow(saturate(1.0 - along), 0.7);
                float wobble = 1.0 + (Noise(ring * 1.4 + float2(_Seed * 9.0, along * 5.0 - t * _Flow * 0.8)) - 0.5)
                    * _Ragged * (0.3 + 1.7 * along) * shell;
                float radius = _Width * shell * open * taper * wobble * (1.0 + 0.5 * _Kick);

                float3 position = float3(ring * radius, along * len);
                float whip = along * along;
                position.xy += _Bend.xy * (whip * len);
                position.xy += (float2(Noise(float2(t * 7.0 + _Seed * 3.0, along * 2.5)),
                    Noise(float2(along * 2.5 + 4.0, t * 7.0 + _Seed * 5.0))) - 0.5) * (_Sway * whip);

                VertexPositionInputs p = GetVertexPositionInputs(position);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uvShellFog = float4(input.uvShell, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(float3(ring, 0.0));
                // the same for every pixel of the flame, or smooth round it: worked out here, not per pixel
                float shiver = 0.85 + 0.15 * Noise(float2(t * 37.0, _Seed * 11.0 + 3.0));
                o.ringShiver = float4(ring, shiver, 0.1 * sin(t * 23.0 + _Seed));
                o.eyeDepth = -p.positionVS.z;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float along = saturate(i.uvShellFog.y);
                float shell = i.uvShellFog.z;
                half inner = saturate((1.0 - shell) * 1.34);
                float reach = 1.0 - along;
                float t = _Time.y;
                float2 ring = i.ringShiver.xy;

                float flow = t * _Flow;
                float n1 = Noise(ring * 1.8 + float2(_Seed * 5.0 + shell * 3.7, along * 5.0 - flow));
                float n2 = Noise(ring * 4.0 + float2(along * 12.0 - flow * 1.6, _Seed * 3.0 + shell * 8.1));
                float f = n1 * 0.62 + n2 * 0.38;

                // the inner tubes get harder edges: a crisp white core inside the soft gas
                half tongue = smoothstep(0.0, lerp(0.4, 0.18, inner), f + 1.35 * reach - 0.78 + inner * 0.15);
                half nozzle = smoothstep(0.0, 0.05, along);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = abs(dot(normalize(i.normalWS), view));
                half limb = 0.25 + 0.75 * smoothstep(0.0, lerp(0.22, 0.1, inner), facing);

                half heat = saturate(reach * 1.15 + (f - 0.5) * 0.5);
                half3 gas = lerp(_TailColor.rgb, _Color.rgb, smoothstep(0.12, 0.6, heat));
                half3 rgb = lerp(gas, _HotColor.rgb, inner * smoothstep(0.3, 0.95, heat));
                half knot = pow(0.5 + 0.5 * cos((along * _Diamonds + i.ringShiver.w) * 6.2832), 6.0);
                rgb += _HotColor.rgb * (knot * inner * reach * 0.8);

                half shiver = i.ringShiver.z;
                // thins out where the tube runs into the car or a wall instead of cutting a hard line
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                half soft = saturate((scene - i.eyeDepth) / SoftDepth);
                half amount = tongue * nozzle * limb * (0.45 + 0.85 * f) * lerp(0.35, 1.0, reach);
                rgb *= amount * _Brightness * saturate(_Strength) * (1.0 + 0.8 * _Kick) * shiver * soft
                    * saturate(ComputeFogIntensity(i.uvShellFog.w));
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
