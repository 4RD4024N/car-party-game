// far ground: flat, slope and low ground blended per pixel by slope and height, lit by sun and sky only
Shader "CarParty/Football Terrain"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Grain (grey)", 2D) = "gray" {}
        _Tile ("Grain tile (m)", Float) = 40
        _TopColor ("Flat ground", Color) = (0.86, 0.9, 0.98, 1)
        _SlopeColor ("Slopes", Color) = (0.3, 0.3, 0.33, 1)
        _LowColor ("Low ground", Color) = (0.07, 0.14, 0.11, 1)
        _Slope ("Slope start, end (normal y)", Vector) = (0.55, 0.75, 0, 0)
        _Low ("Low ground: top (world y), blend (m), flat only", Vector) = (30, 15, 0, 0)
        _Sets ("Texture sets: flat, slopes, low ground (MapSets.hlsl; -1 none)", Vector) = (3, 5, 0, 0)
        [HDR] _LowGlow ("Low ground glow", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _TopColor, _SlopeColor, _LowColor, _LowGlow;
            float4 _Slope, _Low, _Sets;
            float _Tile;
        CBUFFER_END
        #include "MapShared.hlsl"
        #include "MapSets.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fogFactor : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 p = input.positionWS;
                half flatGrain = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xz / _Tile).r;
                half wallGrain = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(p.x + p.z, p.y * 1.7) / (_Tile * 0.6)).r;
                half coarse = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xz / (_Tile * 5.3)).r;
                half grain = lerp(wallGrain, flatGrain, saturate(n.y * n.y * 1.5));
                half level = smoothstep(_Slope.x, _Slope.y, n.y + (grain - 0.5) * 0.3 + (coarse - 0.5) * 0.25);
                half3 albedo = lerp(_SlopeColor.rgb * (0.55 + 0.9 * wallGrain), _TopColor.rgb * (0.88 + 0.24 * flatGrain), level);
                half low = 1.0 - smoothstep(_Low.x - _Low.y, _Low.x, p.y + (coarse - 0.5) * _Low.y * 1.6);
                low *= lerp(1.0, level, _Low.z);
                albedo = lerp(albedo, _LowColor.rgb * (0.65 + 0.7 * grain), low);
                // the ground the pixel mostly is; a mountain fills the picture, so only one set is read
                [branch] if (_MapSetsOn > 0.5)
                {
                    float kind = low > 0.5 ? _Sets.z : level > 0.5 ? _Sets.x : _Sets.y;
                    // three times the size: it is seen from hundreds of metres
                    MapSet set = MapSetAt(max(kind, 0.0), p / 3.0, ddx(p) / 3.0, ddy(p) / 3.0, n, distance(_WorldSpaceCameraPos, p) / 3.0);
                    albedo *= set.ratio;
                    n = MapSetNormal(n, set.lean);
                }
                Light light = GetMainLight();
                half3 color = albedo * (light.color * saturate(dot(n, light.direction)) + SampleSH(n)) + _LowGlow.rgb * (low * low * (0.4 + grain));
                return half4(MixFog(color, input.fogFactor), 1);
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
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
}
