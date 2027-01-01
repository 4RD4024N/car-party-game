// What the blindfolded valet has round the car: wet night asphalt in a pool of light that says nothing of where it is (no lines, no kerbs),
// and mist closing it in. A guide's beep lights the mist on its side, a knock sends a ring over the ground. ValetMode.View.cs moves both meshes.
Shader "CarParty/Valet Blind"
{
    Properties
    {
        [Toggle] _Wall ("The mist (else the ground)", Float) = 0
        _Night ("The dark behind it", Color) = (0.012, 0.016, 0.026, 1)
        _Mist ("Mist", Color) = (0.11, 0.135, 0.18, 1)
        _Asphalt ("Ground", Color) = (0.15, 0.155, 0.17, 1)
        _Lamp ("Lamp light", Color) = (1, 0.86, 0.66, 1)
        _Reach ("Radius, m", Float) = 16
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Night, _Mist, _Asphalt, _Lamp;
                float _Wall, _Reach;
            CBUFFER_END
            float4 _ValetCar;       // place, 1 with the lamps on
            float4 _ValetAhead;     // the car's way (x, z), its half width and half length
            float4 _ValetBeep;      // way to the beep (x, z), how loud it still is
            float4 _ValetKnock;     // where (x, z), seconds since, how hard

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // mist as the camera sees it, drifting; brighter toward a beep
            half3 MistAt(float2 way, float up)
            {
                up = max(up, 0.0);
                float a = atan2(way.x, way.y);
                float2 q = float2(a * 2.2 + _Time.y * 0.035, up * 0.35 - _Time.y * 0.05);
                // no seam behind the car: two turns of it, each fading out at its own
                float n = lerp(MapFbm(q + 9.0), MapFbm(q + float2(-13.8, 9.0)), smoothstep(2.2, 3.14, a));
                float low = exp(-up * 0.34);
                half3 c = _Night.rgb + _Mist.rgb * low * (0.35 + 0.95 * n);
                float toBeep = saturate(dot(way, _ValetBeep.xy));
                c += half3(0.05, 0.19, 0.1) * pow(toBeep, 9.0) * _ValetBeep.z * low * (0.5 + n);
                float ahead = saturate(dot(way, _ValetAhead.xy));
                return c + _Lamp.rgb * pow(ahead, 14.0) * 0.11 * low * (0.4 + n) * _ValetCar.w;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 w = i.positionWS.xz, from = w - _ValetCar.xz;
                float d = length(from);
                // by the way one looks, not by where it stands: ground and dome then meet without an edge
                float2 look = normalize(w - _WorldSpaceCameraPos.xz + 1e-4);
                half3 mist = MistAt(look, _Wall > 0.5 ? i.positionWS.y - _ValetCar.y : 0.0);
                if (_Wall > 0.5) return half4(mist, 1);

                float fp = max(length(fwidth(w)), 1e-4);
                float fine = saturate(0.05 / fp), mid = saturate(0.5 / fp);
                float grain = lerp(0.5, MapNoise(w * 26.0), fine);
                float patch = MapFbm(w * 0.35), wear = lerp(0.5, MapFbm(w * 2.1 + 7.0), mid);
                half3 albedo = _Asphalt.rgb * (0.55 + 0.55 * grain + 0.5 * wear) * (0.8 + 0.5 * patch);
                float wet = smoothstep(0.46, 0.66, patch * 0.75 + wear * 0.3);
                albedo *= lerp(1.0, 0.45, wet);

                // the pool of light by the car, and what its lamps throw ahead of it
                float2 f = _ValetAhead.xy, s = float2(f.y, -f.x);
                float2 own = float2(dot(from, s), dot(from, f));
                float pool = exp(-d * d * 0.028);
                float nose = own.y - _ValetAhead.w;
                float beam = saturate(nose * 0.6) * exp(-max(nose, 0.0) * 0.2) * exp(-pow(own.x / (1.1 + max(nose, 0.0) * 0.38), 2.0)) * _ValetCar.w;
                half3 light = half3(0.62, 0.7, 0.85) * pool * 1.5 + _Lamp.rgb * beam * 4.2;
                half3 c = albedo * light;
                // wet ground gives back the lamps and a little of the mist
                float3 v = normalize(i.positionWS - _WorldSpaceCameraPos);
                float glance = pow(1.0 - saturate(-v.y), 4.0);
                c += wet * (mist * (0.25 + 0.9 * glance) + _Lamp.rgb * beam * (0.06 + 0.5 * glance) * (0.5 + grain));
                // the car's own shade holds it to the ground
                float2 hull = abs(own) - _ValetAhead.zw * 0.86;
                float under = length(max(hull, 0.0)) + min(max(hull.x, hull.y), 0.0);
                c *= lerp(0.1, 1.0, smoothstep(-0.35, 0.85, under));
                // a knock: a ring from where it came
                float r = length(w - _ValetKnock.xy), t = _ValetKnock.z;
                float ring = exp(-pow((r - t * 9.0) * 1.7, 2.0)) * exp(-t * 2.6) * _ValetKnock.w;
                c += half3(0.55, 0.16, 0.07) * ring * (0.5 + 0.7 * wear);
                c = lerp(c, mist, smoothstep(_Reach * 0.3, _Reach * 0.94, d));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
