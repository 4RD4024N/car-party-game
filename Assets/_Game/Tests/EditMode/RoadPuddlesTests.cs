using CarParty.Fx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Tests
{
    public class RoadPuddlesTests
    {
        const int Size = 128;
        const float Metres = 0.5f, Wet = 0.6f;

        // draws the shaders' own standing water over a square of road: red where it stands
        const string Source = @"Shader ""Hidden/CarParty/PuddleTest"" { SubShader { Tags { ""RenderPipeline""=""UniversalPipeline"" } Pass { ZTest Always Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl""
            #include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl""
            #include ""Assets/_Game/Shaders/RaceShared.hlsl""
            float4 _Corner;
            struct V { float4 position : SV_POSITION; };
            V Vert(uint id : SV_VertexID) { V o; o.position = GetFullScreenTriangleVertexPosition(id); return o; }
            half4 Frag(V input) : SV_Target
            {
                float2 cell = floor(input.position.xy);
                return step(0.5, RaceWetness(_Corner.xy + cell * _Corner.z, cell.x / 128.0, cell.y * _Corner.z, 1.0, 0.0).y);
            }
            ENDHLSL } } }";

        [TestCase(40f, 15f)]
        [TestCase(-1500f, -2650f)]
        public void Puddles_StandWhereTheRoadsShaderDrawsThem(float x, float z)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics card.");
            var shader = ShaderUtil.CreateShaderAsset(Source, true);
            var material = new Material(shader);
            var target = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32);
            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            bool async = ShaderUtil.allowAsyncCompilation;
            float before = Shader.GetGlobalFloat("_MapWet");
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Shader.SetGlobalFloat("_MapWet", Wet);
                material.SetVector("_Corner", new Vector4(x, z, Metres, 0f));
                Graphics.SetRenderTarget(target);
                GL.Clear(false, true, Color.clear);
                Assert.IsTrue(material.SetPass(0));
                Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
                picture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                int wet = 0, apart = 0;
                for (int j = 0; j < Size; j++)
                    for (int i = 0; i < Size; i++)
                    {
                        bool drawn = picture.GetPixel(i, j).r > 0.5f;
                        bool found = RoadPuddles.Low(x + i * Metres, z + j * Metres) - RoadPuddles.Dried(i / 128f, j * Metres) > RoadPuddles.Edge(Wet);
                        if (drawn) wet++;
                        if (drawn != found) apart++;
                    }
                Debug.Log($"[RoadPuddles] {wet} of {Size * Size} wet, {apart} apart");
                Assert.Greater(wet, 100, "no water in the picture");
                Assert.Less(apart, wet * 0.02f, "the code's puddles are not the shader's");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                Shader.SetGlobalFloat("_MapWet", before);
                RenderTexture.active = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(picture);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(shader);
            }
        }
    }
}
