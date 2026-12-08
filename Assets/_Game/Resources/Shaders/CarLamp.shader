// a lit car lamp (CarLights' lamp shells, which have no UVs): drawn over the lens, added to it
// _BaseColor is the lamp's colour times its strength (HDR), per renderer from CarLights' property block
// _Lens 0: clear lamp, a bulb in a ringed reflector (headlight, reverse); 1: coloured lens moulded in small prisms (stop, indicator)
// _Hub: the shell's middle and reach in object space, for the hot spot. brightest looked at head on
// _Broken 1: no light, the smashed lens instead: dark, sooty, with pale cracks
Shader "CarParty/Car Lamp"
{
    Properties
    {
        [HDR] _BaseColor("Colour times strength", Color) = (1,1,1,1)
        _BaseMap("Unused (the glow material's slot)", 2D) = "white" {}
        _Lens("Lens: 0 clear reflector, 1 prisms", Range(0,1)) = 0
        _Hub("Middle (object space; w: reach, 0 unknown)", Vector) = (0,0,0,0)
        _Broken("Smashed", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            // light is added, the smashed lens covers: one blend for both
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _BaseMap_ST, _Hub;
                float _Lens, _Broken;
            CBUFFER_END
            #include "CarSurface.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2; float fog : TEXCOORD3;
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                float facing = saturate(dot(n, view));
                // metres per object unit, so the moulding is the same size on any model
                float unit = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float3 p = v.positionOS * unit;
                // 0 at the lamp's middle, about 1 at its edge
                float r = _Hub.w > 1e-6 ? saturate(distance(v.positionOS, _Hub.xyz) / _Hub.w) : 0.5;

                // clear lamp: the bulb's hot spot, the reflector's rings sliding as the eye moves, a fluted glass over it
                float bulb = exp(-r * r * 5.0);
                float rings = 0.78 + 0.22 * cos(r * 24.0 - facing * 4.0);
                float flutes = 0.9 + 0.1 * sin((p.x + p.y * 0.3 + p.z * 0.6) * 520.0);
                float clear = (0.45 + 1.5 * bulb) * rings * flutes * (0.4 + 0.6 * pow(facing, 1.5));

                // coloured lens: small pyramid prisms, each catching the light on the side facing the eye
                float3 q = p * 110.0;
                float3 cell = abs(frac(q) - 0.5);
                float pyramid = 1.0 - 2.0 * max(cell.x, max(cell.y, cell.z));
                float3 lean = frac(q) - 0.5;
                float glint = saturate(0.5 + dot(normalize(lean + 1e-4), view) * 0.5);
                float prisms = 0.7 + 0.5 * pyramid * glint;
                // prisms smaller than a pixel become their average
                prisms = lerp(prisms, 0.82, saturate(length(fwidth(q)) * 1.2 - 0.3));
                float glow = exp(-r * r * 2.2);
                float moulded = (0.6 + 0.75 * glow) * prisms * (0.55 + 0.45 * facing);

                float level = lerp(clear, moulded, saturate(_Lens));
                half3 light = _BaseColor.rgb * level;
                // the hottest part burns towards white whatever the lens colour
                half strength = max(_BaseColor.r, max(_BaseColor.g, _BaseColor.b));
                light = lerp(light, strength.xxx * level, lerp(bulb, glow, saturate(_Lens)) * 0.3);
                light *= ComputeFogIntensity(v.fog);

                half3 shard = 0;
                half cover = 0;
                if (_Broken > 0.001)
                {
                    float crack = Cracks(v.positionOS, 22.0 * unit, float4(_Hub.xyz, max(_Hub.w, 1e-4) * 1.6));
                    float soot = Noise3(p * 60.0);
                    Light sun = GetMainLight();
                    half3 lit = SampleSH(n) + sun.color * saturate(dot(n, sun.direction));
                    cover = _Broken * (0.8 + 0.15 * soot);
                    shard = lerp(half3(0.02, 0.02, 0.02) * (0.6 + 0.8 * soot), half3(0.55, 0.57, 0.6), crack * 0.8) * lit * cover;
                    shard = MixFog(shard, v.fog);
                }
                return half4(light * (1.0 - saturate(_Broken)) + shard, cover);
            }
            ENDHLSL
        }
    }
}
