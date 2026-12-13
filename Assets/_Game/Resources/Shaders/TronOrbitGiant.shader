// the Orbit arena's gas giant (TronMode.Map.Orbit.cs, the TronOrbitPlanet model): no textures. Cloud bands by latitude, their
// edges pushed about by slow wide noise in two decks that turn round the pole at their own pace, one storm, day and night from
// the main light with a soft terminator, air glowing at the limb and the rings' shadow lying across it.
// _Pole (world) is set by the code: latitude is measured from it and from where a point is on the ball, not from the model's axes
Shader "CarParty/Tron Orbit Giant"
{
    Properties
    {
        _Belt ("Belts (dark)", Color) = (0.24, 0.18, 0.42, 1)
        _Mid ("Between", Color) = (0.55, 0.34, 0.52, 1)
        _Zone ("Zones (light)", Color) = (0.93, 0.79, 0.7, 1)
        _Accent ("Accent", Color) = (0.78, 0.56, 0.6, 1)
        _Polar ("Poles", Color) = (0.16, 0.13, 0.3, 1)
        _Bands ("Bands", Float) = 13
        _Warp ("Band warp", Range(0, 0.3)) = 0.07
        _WarpScale ("Warp size", Float) = 2.4
        _Drift ("Drift (rad / s)", Float) = 0.012
        _Storm ("Storm (xyz: where on the ball, y the pole; w: size)", Vector) = (0.6, -0.36, 0.72, 0.17)
        _StormColor ("Storm", Color) = (0.86, 0.47, 0.4, 1)
        _Pole ("Pole (world)", Vector) = (0, 1, 0, 0)
        _Exposure ("Brightness", Float) = 0.5
        _Night ("Night side", Color) = (0.03, 0.025, 0.06, 1)
        _Twilight ("Light at the terminator", Color) = (1, 0.55, 0.42, 1)
        _Terminator ("Terminator softness", Range(0.01, 0.6)) = 0.2
        [HDR] _RimColor ("Air glow", Color) = (0.42, 0.4, 0.95, 1)
        _RimPower ("Air glow falloff", Range(0.5, 8)) = 3.2
        _Ring ("Rings (x inner, y outer: planet radii; z shadow)", Vector) = (1.3, 2.15, 0.7, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Belt, _Mid, _Zone, _Accent, _Polar, _StormColor, _Night, _Twilight, _RimColor;
            float4 _Storm, _Pole, _Ring;
            float _Bands, _Warp, _WarpScale, _Drift, _Exposure, _Terminator, _RimPower;
        CBUFFER_END
        #include "TronOrbit.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            struct A { float4 positionOS : POSITION; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;    // out from the middle
                float3 around : TEXCOORD2;      // the same in the planet's own frame, y along its pole
                float3 sun : TEXCOORD3;         // toward the sun, in that frame
            };

            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                float3 n = TransformObjectToWorldDir(v.positionOS.xyz);
                o.normalWS = n;
                float3 pole = normalize(_Pole.xyz);
                float3 side = normalize(cross(pole, abs(pole.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0)));
                float3 ahead = cross(side, pole);
                o.around = float3(dot(n, side), dot(n, pole), dot(n, ahead));
                Light mainLight = GetMainLight();
                float3 toSun = mainLight.direction;
                o.sun = float3(dot(toSun, side), dot(toSun, pole), dot(toSun, ahead));
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.around);
                float3 n = normalize(i.normalWS);
                float t = _Time.y * _Drift;
                float3 a = OrbitTurn(d, t), b = OrbitTurn(d, 2.0 - 0.55 * t);

                // the push: wide and slow, long along the bands
                float3 squash = float3(1.0, 2.6, 1.0) * _WarpScale;
                float push = OrbitNoise3(a * squash + 3.7) - 0.5;
                push += (OrbitNoise3(b * squash * 2.2 + 11.3) - 0.5) * 0.45;
                float y = d.y + push * _Warp * (1.0 - d.y * d.y);

                float k = y * _Bands;
                float band = 0.5 + 0.42 * sin(k) + 0.24 * sin(k * 2.3 + 1.7) + 0.2 * sin(k * 0.47 + 0.6);
                half3 albedo = lerp(_Belt.rgb, _Mid.rgb, smoothstep(0.05, 0.5, band));
                albedo = lerp(albedo, _Zone.rgb, smoothstep(0.45, 0.95, band));
                float accent = 0.5 + 0.5 * sin(k * 0.83 + 4.0 + push * 3.0);
                albedo = lerp(albedo, _Accent.rgb, accent * accent * 0.3);
                // streaks inside the bands, gone before they are as thin as a pixel
                albedo *= 1.0 + 0.05 * sin(k * 7.0 + push * 9.0) * saturate(1.0 - fwidth(k) * 4.0);

                // the storm rides the first deck: an oval, darker round its rim
                float3 spot = (a - normalize(_Storm.xyz)) * float3(1.0, 2.2, 1.0);
                float storm = 1.0 - smoothstep(0.35, 1.0, length(spot) / max(_Storm.w, 1e-3));
                albedo = lerp(albedo, _StormColor.rgb, storm * 0.85) * (1.0 - storm * (1.0 - storm) * 1.2);

                albedo = lerp(albedo, _Polar.rgb, smoothstep(0.6, 0.98, abs(d.y)));

                Light sun = GetMainLight();
                float ndl = dot(n, sun.direction);
                float wrap = saturate((ndl + _Terminator) / (1.0 + _Terminator));
                float sunlit = wrap * smoothstep(0.0, 0.3, wrap);
                half3 sunlight = sun.color * lerp(_Twilight.rgb, half3(1.0, 1.0, 1.0), smoothstep(0.0, 0.5, wrap));

                // the rings' shadow: from here toward the sun, where that crosses the rings' plane
                float3 s = i.sun;
                float climb = abs(s.y) > 1e-3 ? s.y : 1e-3;
                float reach = -d.y / climb;
                float u = (length(d.xz + s.xz * reach) - _Ring.x) / max(_Ring.y - _Ring.x, 1e-3);
                float shade = OrbitRingDensity(u, 0.02) * step(0.0, reach) * _Ring.z;

                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(dot(n, view));
                float limb = 0.5 + 0.5 * sqrt(ndv);
                half3 color = albedo * (sunlight * (sunlit * limb * (1.0 - shade) * _Exposure) + _Night.rgb);

                // air: a glow at the limb where the sun reaches, a breath of it on the night side
                float rim = pow(1.0 - ndv, _RimPower);
                color += _RimColor.rgb * (rim * (0.05 + smoothstep(-0.25, 0.4, ndl)));
                return half4(color, 1);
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV NormalsVert(float4 positionOS : POSITION)
            {
                DV o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.normalWS = TransformObjectToWorldDir(positionOS.xyz);
                return o;
            }
            half4 NormalsFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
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
}
