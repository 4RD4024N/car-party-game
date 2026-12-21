// underglow pool on the ground (Cars.NeonUnderglow): a soft oval halo round the car, brightest under it, fading out evenly. One pass lights the ground (multiplies
// what is there, so asphalt takes the colour like a lamp would, instead of a flat sticker), a weaker additive pass keeps it visible on
// dark ground. On a wet road (_MapWet) the glow runs out towards the camera as a reflection does.
Shader "Hidden/CarParty/Neon Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.2, 0.6, 1)
        _Fade ("Fade", Float) = 1
        _Size ("Quad size (m)", Vector) = (4, 6.5, 0, 0)
        _Rect ("Tube rectangle half size (m)", Vector) = (0.8, 1.9, 0, 0)
        _Reach ("Falloff outside (m)", Float) = 0.45
        _Light ("Lighting strength", Float) = 2.2
        _Glow ("Additive strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Fade;
            float4 _Size;
            float4 _Rect;
            float _Reach;
            float _Light;
            float _Glow;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; float3 toCamera : TEXCOORD2; };

        // 0 dry .. 1 wet road (HarbourNight)
        float _MapWet;

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            o.uv = input.uv;
            o.fog = ComputeFogFactor(o.positionCS.z);
            // the camera's side of the quad, in its own plane (quad space, scaled to metres by _Size in the fragment)
            float3 eye = mul(GetWorldToObjectMatrix(), float4(_WorldSpaceCameraPos, 1.0)).xyz;
            o.toCamera = eye - input.positionOS.xyz;
            return o;
        }

        // how much light reaches this point of the ground, 0..1
        float Intensity(float2 uv, float3 toCamera)
        {
            float2 p = (uv - 0.5) * _Size.xy;
            // dies out round, well inside the quad's border (taken before the wet stretch, which never reaches the border)
            float border = smoothstep(1.0, 0.8, length(p / (_Size.xy * 0.5)));
            // wet: what lies towards the camera is drawn nearer the tubes, so the light runs out to the viewer as a streak
            // only seen low across the road: looking down from above a wet road shows no streak (and right under the camera
            // the direction to it turns round, which drew a spike there)
            float2 view = toCamera.xz * _Size.xy;
            float across = length(view);
            float grazing = smoothstep(0.35, 0.8, across * rsqrt(across * across + toCamera.y * toCamera.y));
            view /= max(across, 1e-4);
            float towards = max(dot(p, view), 0.0);
            p -= view * towards * (0.65 * saturate(_MapWet) * grazing);
            // a round halo, not the tubes' rectangle: an oval around the car, soft from the middle out (gaussian), no hard band
            float2 radii = _Rect.xy + max(_Reach, 0.05);
            float e = length(p / radii);
            float i = exp(-e * e * 1.3);
            return i * border * saturate(_Fade);
        }
        ENDHLSL

        Pass
        {
            Name "NeonLight"
            Tags { "LightMode" = "UniversalForward" }
            // dst * (1 + src): lights the ground with its own albedo
            Blend DstColor One
            ZWrite Off
            // lies on the ground: pulled forward so it wins over it
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = _Color.rgb * (Intensity(input.uv, input.toCamera) * _Light);
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "NeonGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = _Color.rgb * (Intensity(input.uv, input.toCamera) * _Glow * (1.0 + 1.2 * saturate(_MapWet)));
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
