// underglow pool on the ground (Cars.NeonUnderglow): a soft oval halo round the car, brightest under it, fading out evenly. A box on
// the ground, its halo laid over whatever the depth texture shows inside it (as the Car Contact Shadow does), so it follows ramps, crests and kerbs. One pass lights the ground (multiplies
// what is there, so asphalt takes the colour like a lamp would, instead of a flat sticker), a weaker additive pass keeps it visible on dark ground.
Shader "Hidden/CarParty/Neon Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.2, 0.6, 1)
        _Fade ("Fade", Float) = 1
        _Size ("Box: width, length, height (m)", Vector) = (4, 6.5, 2, 0)
        _Rect ("Tube rectangle half size (m)", Vector) = (0.8, 1.9, 0, 0)
        _Reach ("Falloff outside (m)", Float) = 0.45
        _Light ("Lighting strength", Float) = 2.2
        _Glow ("Additive strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-399" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Fade;
            float4 _Size;
            float4 _Rect;
            float _Reach;
            float _Light;
            float _Glow;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            return o;
        }

        // how much light reaches this point of the ground, 0..1
        float Halo(float2 p)
        {
            // dies out round, well inside the quad's border
            float border = smoothstep(1.0, 0.8, length(p / (_Size.xy * 0.5)));
            // a round halo, not the tubes' rectangle: an oval around the car, soft from the middle out (gaussian), no hard band
            float2 radii = _Rect.xy + max(_Reach, 0.05);
            float e = length(p / radii);
            float i = exp(-e * e * 1.3);
            return i * border * saturate(_Fade);
        }

        // the halo at this pixel's ground, and the fog there
        float Intensity(Varyings input, out float fog)
        {
            float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
            float3 world = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
            float3 n = normalize(cross(ddy(world), ddx(world)));
            float3 p = TransformWorldToObject(world) * _Size.xzy; // metres, y up from the ground under the car
            clip(_Size.xzy * 0.5 - abs(p));
            fog = ComputeFogFactor(TransformWorldToHClip(world).z);
            // the ground itself: walls and the car's sides do not face up, its floor and bonnet stand too high. Past the bumpers
            // the ground may climb (the foot of a ramp)
            float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
            float2 off = abs(p.xz);
            float out_ = max(0.0, max(off.x - _Rect.x, off.y - _Rect.y));
            float along = saturate(off.y / _Rect.y);
            float top = 0.14 + 0.12 * along * along + 0.6 * out_;
            float ground = smoothstep(0.5, 0.8, abs(dot(n, up))) * (1.0 - smoothstep(top, top + 0.1, p.y))
                         * smoothstep(-0.5, -0.38, p.y / _Size.z);
            return Halo(p.xz) * ground;
        }
        ENDHLSL

        Pass
        {
            Name "NeonLight"
            Tags { "LightMode" = "UniversalForward" }
            // dst * (1 + src): lights the ground with its own albedo
            Blend DstColor One
            ZWrite Off
            // the far faces, so it still draws with the lens inside the box
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                float fog;
                half3 colour = _Color.rgb * (Intensity(input, fog) * _Light);
                colour = MixFogColor(colour, half3(0, 0, 0), fog);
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
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                float fog;
                half3 colour = _Color.rgb * (Intensity(input, fog) * _Glow);
                colour = MixFogColor(colour, half3(0, 0, 0), fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
