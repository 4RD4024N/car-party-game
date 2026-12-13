// the Orbit arena's stars (TronMode.Map.Orbit.cs: a ball round the camera). Adds light, on the far plane: behind everything that
// writes depth, and drawn first of the see-through things (after the sky itself, which would paint over anything drawn sooner).
// Only the ball's directions are used: the stars are endlessly far, wherever the camera is and however big the ball.
// Stars: one a cell at most on the faces of a cube, a pixel or so wide at any size of screen, a few of them big with a halo; they
// twinkle a little. A faint band of glow with dust lanes and more stars runs round the sky, at right angles to _BandAxis
Shader "CarParty/Tron Orbit Stars"
{
    Properties
    {
        _Brightness ("Star brightness", Float) = 1.6
        _Density ("Cells across half a cube face", Float) = 52
        _Chance ("Cells with a star", Range(0, 1)) = 0.45
        _Falloff ("Fewer bright ones", Range(1, 12)) = 5
        _Twinkle ("Twinkle", Range(0, 1)) = 0.25
        _Cool ("Cool stars", Color) = (0.72, 0.82, 1, 1)
        _Warm ("Warm stars", Color) = (1, 0.84, 0.68, 1)
        _BandAxis ("Band: xyz its axis, w how narrow", Vector) = (0.45, 0.8, -0.4, 9)
        [HDR] _NebulaA ("Band glow", Color) = (0.2, 0.24, 0.55, 1)
        [HDR] _NebulaB ("Band glow, warm", Color) = (0.5, 0.26, 0.5, 1)
        _Nebula ("Band glow strength", Float) = 0.07
        _BandStars ("More stars in the band", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-400" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Cool, _Warm, _NebulaA, _NebulaB;
                float4 _BandAxis;
                float _Brightness, _Density, _Chance, _Falloff, _Twinkle, _Nebula, _BandStars;
            CBUFFER_END
            #include "TronOrbit.hlsl"

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            V Vert(A v)
            {
                V o;
                float3 dir = TransformObjectToWorldDir(v.positionOS.xyz);
                o.dir = dir;
                o.positionCS = TransformWorldToHClip(GetCameraPositionWS() + dir * 100.0);
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * 1e-6;
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - 1e-6);
                #endif
                return o;
            }

            // stars of one size: uv is the place on a cube face (-1..1), cells how many cells half of it holds. One star a cell at
            // most, kept clear of the cell's walls, so no neighbour is asked and nothing shows on the seams between faces.
            // size: its width in pixels, halo: a soft glow round it
            half3 Stars(float2 uv, float cubeFace, float cells, float chance, float size, float halo, float seed)
            {
                float2 g = uv * cells;
                float2 cell = floor(g);
                float3 h = OrbitHash23(cell + cubeFace * 131.0 + seed);
                float3 k = OrbitHash23(cell.yx + cubeFace * 57.0 + seed + 7.7);
                float px = min(length(fwidth(g)) * 0.71, 0.08);
                float r = max(px * size, 1e-5);
                float away = length(g - cell - (0.2 + 0.6 * h.xy));
                float core = saturate(1.0 - away / r);
                float glow = saturate(1.0 - away / 0.2);
                float shine = core * core + halo * glow * glow * glow;
                float brightness = 0.12 + 0.88 * pow(k.x, _Falloff);
                float twinkle = 1.0 + _Twinkle * sin(_Time.y * (1.0 + 4.0 * k.y) + k.z * 6.2831853);
                half3 tint = lerp(_Cool.rgb, _Warm.rgb, k.z);
                tint = lerp(tint, half3(1.0, 1.0, 1.0), 0.45);
                return tint * (shine * brightness * twinkle * step(h.z, chance));
            }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 ad = abs(d);
                float m = max(ad.x, max(ad.y, ad.z));
                float2 uv = (ad.x >= m ? d.yz : (ad.y >= m ? d.zx : d.xy)) / m;
                float cubeFace = ad.x >= m ? (d.x > 0.0 ? 1.0 : 2.0) : (ad.y >= m ? (d.y > 0.0 ? 3.0 : 4.0) : (d.z > 0.0 ? 5.0 : 6.0));
                // a cube's face holds more sky toward its middle than at its corners: spread the cells by angle, and thin the stars
                // by what is left of the difference, so no cube shows in the sky
                float2 uu = 1.0 + uv * uv;
                float even = uu.x * uu.y / pow(uu.x + uu.y - 1.0, 1.5);
                uv = atan(uv) * 1.2732395;

                // the band: glow in clouds, dust lanes down its middle
                float h = dot(d, normalize(_BandAxis.xyz));
                float band = exp(-h * h * _BandAxis.w);
                float3 q = d * 2.1;
                float broad = OrbitNoise3(q + 3.1);
                float billow = OrbitNoise3(q * 2.3 + broad * 1.5 + 9.7);
                float lanes = smoothstep(0.4, 0.75, OrbitNoise3(q * 3.7 + 21.0));
                float cloud = band * (0.3 + 0.7 * smoothstep(0.25, 0.85, broad * 0.6 + billow * 0.4)) * (1.0 - 0.6 * lanes * band);
                half3 color = lerp(_NebulaA.rgb, _NebulaB.rgb, billow) * (cloud * _Nebula);

                float cells = floor(max(_Density, 4.0));
                float crowd = band * _BandStars;
                half3 stars = Stars(uv, cubeFace, cells, (_Chance + crowd * 0.4) * even, 1.5, 0.0, 0.0);
                stars += Stars(uv, cubeFace, floor(cells * 0.28), 0.3 * even, 2.4, 0.22, 43.0) * 1.8;
                // the band's own: many and dim, the grain of it
                stars += Stars(uv, cubeFace, cells * 2.0, crowd * (1.0 - 0.7 * lanes) * even, 1.2, 0.0, 91.0) * 0.35;
                color += stars * _Brightness;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
