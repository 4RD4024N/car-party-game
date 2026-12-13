// Marina Gecesi's harbour at night: calm dark water with a slow swell and fine ripples, the dusk sky mirrored at a glancing
// look, the far shore's lit windows smeared into wavering streaks by the ripples, glints of the sun, the floodlights and the
// cars' lamps (URP's lighting on a glossy surface), the quay's foot showing through where it is shallow and a thin lap of
// foam against it. Drawn after the opaque scene (reads its depth and colour, writes depth, no blending). Far off the ripples
// calm and the windows blur to a glow, so the water does not glitter or beat against the pixels.
Shader "CarParty/Race Marina Water"
{
    Properties
    {
        [MainColor] _BaseColor ("Deep water", Color) = (0.03, 0.1, 0.13, 1)
        _ShallowColor ("Shallow water", Color) = (0.1, 0.3, 0.3, 1)
        _DepthFade ("Gone dark by (m)", Float) = 3
        _Clarity ("Seen into (m)", Float) = 1.2
        _Smoothness ("Smoothness", Range(0, 1)) = 0.94
        _HorizonGlow ("Far shore glow (mirrored)", Color) = (0.75, 0.5, 0.35, 1)
        _CityLights ("Far shore windows (mirrored)", Range(0, 6)) = 2.2
        _CityHeight ("Far shore height (rad)", Range(0.01, 0.25)) = 0.07
        _WindowSize ("Window (rad)", Float) = 0.006
        _RippleSize ("Ripple length (m)", Float) = 2.5
        _RippleStrength ("Ripple slope", Range(0, 1)) = 0.16
        _SwellSize ("Swell length (m)", Float) = 24
        _SwellStrength ("Swell slope", Range(0, 0.5)) = 0.06
        _WaveSpeed ("Wave speed", Float) = 0.6
        _WindAngle ("Wind direction (deg)", Float) = 215
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
        _FoamColor ("Foam", Color) = (0.8, 0.82, 0.8, 1)
        _FoamWidth ("Foam width (m of depth)", Float) = 0.25
        _Foam ("Foam", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _ShallowColor, _HorizonGlow, _FoamColor;
            float _DepthFade, _Clarity, _Smoothness, _CityLights, _CityHeight, _WindowSize;
            float _RippleSize, _RippleStrength, _SwellSize, _SwellStrength, _WaveSpeed, _WindAngle, _Refraction, _FoamWidth, _Foam;
        CBUFFER_END

        #include "RaceMarinaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarinaVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            // the far shore mirrored: towers of lit windows standing on the horizon all round (a reflected direction's
            // azimuth and height above the horizon); `blur` (rad) softens the windows to the towers' glow
            float3 FarShore(float azimuth, float elevation, float blur)
            {
                if (elevation < 0.0) return 0;
                const float towers = 160.0;                         // round the whole horizon
                float column = floor(azimuth / 6.2831853 * towers);
                float2 kind = MapHash22(float2(column, 4.1));
                float top = _CityHeight * (0.15 + 0.85 * kind.x * kind.x) * step(0.3, kind.y);
                float inside = 1.0 - smoothstep(top - blur, top + blur, elevation);
                float size = max(_WindowSize, 1e-4);
                float2 cell = float2(azimuth, elevation) / size;
                float lit = step(0.7, MapHash21(floor(cell) + column * 3.1));
                float pane = step(0.2, frac(cell.x)) * step(0.25, frac(cell.y));
                // windows a few pixels or less: their average
                float sharp = saturate(size / max(blur, 1e-5) * 0.25 - 0.5);
                float windows = lerp(0.3 * 0.62, lit * pane, sharp);
                float3 tint = lerp(float3(1.0, 0.72, 0.42), float3(0.75, 0.88, 1.0), step(0.75, MapHash21(float2(column, 9.3))));
                return tint * (windows * inside);
            }

            half4 Frag(MarinaVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float fp = MarinaFootprint(p);
                float t = _Time.y * _WaveSpeed;
                float wind = radians(_WindAngle);
                float2 drift = float2(cos(wind), sin(wind));

                // a slow swell of three long waves and two drifting layers of ripples; the ripples calm with distance
                float2 swell = 0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float angle = wind + (i - 1.0) * 0.5;
                    float2 d = float2(cos(angle), sin(angle));
                    float k = 6.2831853 / max(_SwellSize * (1.0 - 0.22 * i), 1.0);
                    swell += d * cos(dot(d, p.xz) * k - sqrt(9.81 * k) * t + i * 2.1) / (1.0 + i * 0.5);
                }
                float size = max(_RippleSize, 0.1);
                float2 a = p.xz / size + drift * (t * 0.25);
                float2 b = p.xz / (size * 0.43) - drift.yx * (t * 0.33) + 5.3;
                float a0 = MapNoise(a), b0 = MapNoise(b);
                float2 ripple = float2(MapNoise(a + float2(0.15, 0.0)) - a0, MapNoise(a + float2(0.0, 0.15)) - a0)
                    + float2(MapNoise(b + float2(0.15, 0.0)) - b0, MapNoise(b + float2(0.0, 0.15)) - b0) * 0.6;
                ripple /= 0.15;
                float calm = MarinaKeep(fp, size * 0.6);
                float2 slope = swell * _SwellStrength + ripple * (_RippleStrength * lerp(0.2, 1.0, calm));
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));

                // what lies under: the scene's depth and colour, bent a little by the ripples where the water is deep enough
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float surfaceEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float rawStraight = SampleSceneDepth(screenUV);
                float depthStraight = max(p.y - ComputeWorldSpacePosition(screenUV, rawStraight, UNITY_MATRIX_I_VP).y, 0.0);
                float2 bentUV = screenUV + n.xz * (_Refraction * saturate(depthStraight * 2.0) / max(surfaceEye * 0.1, 1.0));
                float rawBent = SampleSceneDepth(bentUV);
                bool bent = LinearEyeDepth(rawBent, _ZBufferParams) > surfaceEye + 0.02;
                float2 bedUV = bent ? bentUV : screenUV;
                float rawBed = bent ? rawBent : rawStraight;
                float depth = max(p.y - ComputeWorldSpacePosition(bedUV, rawBed, UNITY_MATRIX_I_VP).y, 0.0);
                float thickness = max(LinearEyeDepth(rawBed, _ZBufferParams) - surfaceEye, 0.0);
                half3 scene = SampleSceneColor(bedUV);

                // the water itself under URP's lighting: its dark body, the sky's reflection, the lamps' and the sun's glints
                float deep = 1.0 - exp(-depth / max(_DepthFade, 0.01));
                float3 body = lerp(_ShallowColor.rgb, _BaseColor.rgb, deep);
                half3 colour = MarinaLitNoFog(input, n, v, (half3)body, 0, (half)_Smoothness, 1, (half3)0);

                // the far shore and its glow, mirrored at a glancing look
                float nv = saturate(dot(n, v));
                float fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                float3 r = reflect(-v, n);
                float elevation = asin(saturate(r.y));
                float azimuth = atan2(r.z, r.x) + PI;
                float blur = max(fwidth(elevation), fwidth(r.x) + fwidth(r.z)) + 1e-4;
                float3 shore = FarShore(azimuth, elevation, blur) * _CityLights;
                float3 glow = _HorizonGlow.rgb * exp(-max(elevation, 0.0) / max(_CityHeight * 0.8, 0.01));
                colour += (half3)((shore + glow) * fresnel);

                // see into it where it is shallow, the quay's foot through it
                float murk = 1.0 - exp(-thickness / max(_Clarity, 0.01));
                half3 under = scene * lerp(float3(1, 1, 1), _ShallowColor.rgb * 3.0, saturate(depth * 2.0));
                colour = lerp(under, colour, saturate(max(murk, fresnel)));

                // a thin lap of foam against the shore and the quay
                float shoreLine = saturate(1.0 - depthStraight / max(_FoamWidth, 0.01));
                float lap = sin(depthStraight / max(_FoamWidth, 0.01) * 6.0 - _Time.y * 1.6 + a0 * 4.0) * 0.5 + 0.5;
                float foam = smoothstep(0.55, 0.75, shoreLine * (0.6 + 0.4 * lap) + (b0 - 0.5) * 0.3) * _Foam;
                half3 foamLit = _FoamColor.rgb * (GetMainLight().color * 0.3 + SampleSH(float3(0, 1, 0)));
                colour = lerp(colour, foamLit, saturate(foam));

                colour = MixFog(colour, input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
