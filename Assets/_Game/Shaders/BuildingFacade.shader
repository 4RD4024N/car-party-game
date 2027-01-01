// walls of the kit's buildings (GulfNightKit: towers, offices, flats, works) with windows that have rooms behind them.
// UV0 is the wall in metres; UV1 counts window bays across and storeys up (below 0: a plain wall or a roof), so every
// model says how its windows sit and no window geometry is needed. Behind each pane a room is traced (floor, ceiling,
// walls, something standing in it), some share a room, some have blinds. Who is at home is decided room by room, with
// dark and busy storeys and a lit staircase, differently on every face of every building. More lights come on as the
// map's sun gets weaker, so one material serves day and night
Shader "CarParty/Building Facade"
{
    Properties
    {
        [Header(Wall)]
        _BaseColor ("Wall", Color) = (0.85, 0.8, 0.7, 1)
        _Band ("Storey band", Color) = (0.7, 0.66, 0.58, 1)
        _BandHeight ("Band height (share of a storey)", Range(0, 0.5)) = 0.12
        _Smoothness ("Wall smoothness", Range(0, 1)) = 0.2
        _Ribs ("Ribbed sheet metal", Range(0, 1)) = 0
        _Stain ("Weathering", Range(0, 1)) = 0.25
        [NoScaleOffset] _DetailMap ("Wall detail (Art/MapPaint: R tone, G cavity, B smoothness)", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _DetailNormal ("Wall detail's normal map", 2D) = "bump" {}
        _DetailTile ("Wall detail tile (m)", Float) = 2.5
        _DetailStrength ("Wall detail strength", Range(0, 1)) = 0
        _DetailFar ("Wall detail gone by (m)", Float) = 70
        _DetailBump ("Wall joint depth (m)", Float) = 0.015

        [Header(Windows)]
        _Cell ("Bay width, storey height (m)", Vector) = (3.2, 3.4, 0, 0)
        _Opening ("Window size (share of the bay)", Vector) = (0.62, 0.56, 0, 0)
        _Raise ("Window's middle above the storey's (share)", Range(-0.3, 0.3)) = 0.04
        _Reveal ("Set back into the wall (m)", Range(0, 0.6)) = 0.22
        _Frame ("Frame", Color) = (0.9, 0.9, 0.88, 1)
        _FrameWidth ("Frame width (m)", Range(0.02, 0.2)) = 0.07
        _Panes ("Panes across", Range(1, 6)) = 2
        _PaneRows ("Panes up", Range(1, 4)) = 1
        _Glass ("Glass", Color) = (0.42, 0.56, 0.62, 1)
        _Mirror ("Reflection head-on", Range(0, 1)) = 0.14

        [Header(Rooms)]
        _RoomBays ("Bays per room", Range(1, 4)) = 1
        _RoomDepth ("Room depth (m)", Range(1, 12)) = 4.5
        _Office ("Office (storeys lit together, strip lights) or home", Range(0, 1)) = 0
        _Blinds ("Blinds and curtains", Range(0, 1)) = 0.6
        _LitDay ("Lit by day", Range(0, 1)) = 0.08
        _LitNight ("Lit at night", Range(0, 1)) = 0.42
        _Glow ("Brightness at night", Range(0, 4)) = 1.5
        _Warm ("Warm light", Color) = (1, 0.74, 0.42, 1)
        _Cool ("Cool light", Color) = (0.82, 0.93, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Band, _Frame, _Glass, _Warm, _Cool;
            float4 _Cell, _Opening;
            float _BandHeight, _Smoothness, _Ribs, _Stain, _Raise, _Reveal, _FrameWidth, _Panes, _PaneRows, _Mirror;
            float _RoomBays, _RoomDepth, _Office, _Blinds, _LitDay, _LitNight, _Glow;
            float _DetailTile, _DetailStrength, _DetailFar, _DetailBump;
        CBUFFER_END
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        TEXTURE2D(_DetailNormal);
        float _MapPaintDetailOff;

        #define CARPARTY_RACE_DEPTH_PASSES
        #define RACE_HARD
        #include "RaceShared.hlsl"
        #include "WindowRooms.hlsl"
        #include "MapDetail.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float4 uv : TEXCOORD3;                      // xy: metres, zw: bay and storey
                nointerpolation float2 face : TEXCOORD4;    // one number pair per face of a building
                float fog : TEXCOORD5;
            };

            Varyings Vert(RaceAttributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(input.uv, input.uv2);
                o.fog = ComputeFogFactor(o.positionCS.z);
                // the foot of the face's middle line: the same at all its corners, batched or not
                float3 foot = o.positionWS - o.tangentWS * input.uv.x;
                o.face = floor(foot.xz / 3.0 + 0.237) + floor(o.normalWS.xz * 7.0 + 0.5) * 31.0;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float footprint = RaceFootprint(p);
                float night = WindowNight();
                bool windowed = input.uv.z > -0.5 && abs(n.y) < 0.5;

                // ---- the wall
                float stain = MapFbm(float2(input.uv.x * 0.35 + input.face.x, input.uv.y * 0.12));
                half3 wall = _BaseColor.rgb * lerp(1.0, 0.78 + 0.36 * stain, _Stain);
                if (_Ribs > 0.0)
                    wall *= 1.0 - _Ribs * 0.3 * lerp(0.5, RaceStripe(input.uv.x / 0.45, footprint / 0.45), RaceKeep(footprint, 0.45));
                float2 cell = input.uv.zw, size = _Cell.xy;
                if (windowed)
                {
                    float band = RaceBox(frac(cell.y), -1.0, _BandHeight, max(footprint / size.y, 0.004));
                    wall = lerp(wall, _Band.rgb, band * step(0.001, _BandHeight));
                }
                // the wall's material, as Map Painted draws it (plaster, brick, concrete, sheet), in the wall's own colour
                float strength = _DetailStrength * (1.0 - _MapPaintDetailOff) * RaceNear(p, _DetailFar);
                float2 duv = input.uv.xy / max(_DetailTile, 0.001);
                float2 duvx = ddx(duv), duvy = ddy(duv);
                half3 d = half3(0.5, 1, 0.5);
                float2 lean = 0;
                [branch] if (strength > 0.01)
                {
                    d = SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, duv, duvx, duvy).rgb;
                    lean = MapDetailLean(SAMPLE_TEXTURE2D_GRAD(_DetailNormal, sampler_DetailMap, duv, duvx, duvy), MapDetailRelief(_DetailBump, _DetailTile) * strength);
                }
                half cavity = saturate(d.g * 1.5);
                wall *= (1.0 + (d.r - 0.5) * 1.6 * strength) * lerp(1.0, cavity, strength * 0.6);
                half wallSmooth = saturate(_Smoothness + (d.b - 0.5) * 0.6 * strength);
                // joints and seams bend the wall's light: along the wall and up it, as the UVs run in metres
                float3 along = SafeNormalize(input.tangentWS - n * dot(input.tangentWS, n));
                float3 upWall = float3(0, 1, 0) - n * n.y;
                float3 wallN = normalize(n + along * lean.x + upWall * lean.y);
                if (!windowed) return half4(RaceLit(p, input.positionCS, input.fog, wallN, wall, 0, wallSmooth, 1), 1);

                // ---- the opening; across and up in metres from the window's middle
                float2 id = floor(cell);
                float2 at = (frac(cell) - float2(0.5, 0.5 + _Raise)) * size;
                float2 open = _Opening.xy * size * 0.5;
                float edge = max(footprint, 0.01);
                float inside = RaceBox(at.x, -open.x, open.x, edge) * RaceBox(at.y, -open.y, open.y, edge);
                if (inside <= 0.002) return half4(RaceLit(p, input.positionCS, input.fog, wallN, wall, 0, wallSmooth, 1), 1);

                float3 t = normalize(input.tangentWS - n * dot(input.tangentWS, n));
                float3 look = normalize(p - _WorldSpaceCameraPos);
                // into the wall is +z
                float3 ray = float3(dot(look, t), look.y, max(-dot(look, n), 0.04));
                float2 pane = at + ray.xy / ray.z * _Reveal;
                float glassy = RaceBox(pane.x, -open.x, open.x, edge) * RaceBox(pane.y, -open.y, open.y, edge);
                // the wall's light only where wall is seen: half of a glass tower has none
                half3 colour = 0;
                if (inside < 0.998 || glassy < 0.998) colour = RaceLit(p, input.positionCS, input.fog, wallN, wall, 0, wallSmooth, 1);
                half3 revealLit = colour * (pane.y > open.y ? 0.45 : pane.y < -open.y ? 1.05 : 0.68);

                // ---- the room behind
                float bays = max(1.0, round(_RoomBays));
                float shift = floor(MapHash21(float2(id.y, input.face.x + 2.3)) * bays);
                WindowPane w;
                w.at = pane;
                w.open = open;
                w.id = id;
                w.room = float2(floor((id.x + shift) / bays), id.y);
                w.seed = input.face;
                w.box = float3(size.x * bays, size.y * 0.92, _RoomDepth);
                w.from = float2((cell.x + shift - w.room.x * bays) * size.x + (pane.x - at.x), pane.y + size.y * (0.46 + _Raise));
                w.bay = size.x;
                RoomStyle style;
                style.depth = _RoomDepth;
                style.office = _Office;
                style.blinds = _Blinds;
                style.litDay = _LitDay;
                style.litNight = _LitNight;
                style.glow = _Glow;
                style.mirror = _Mirror;
                style.frameWidth = _FrameWidth;
                style.panes = float2(_Panes, _PaneRows);
                style.warm = _Warm.rgb;
                style.cool = _Cool.rgb;
                style.glass = _Glass.rgb;
                style.frame = _Frame.rgb;
                half3 glass = MixFog(WindowSeen(w, style, n, t, look, footprint, night), input.fog);
                half3 window = lerp(revealLit, glass, glassy);
                return half4(lerp(colour, window, inside), 1);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
