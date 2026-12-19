// body of an editor method, run by car_shots.py through MCP for Unity (C# 6, no scripts added to the project)
string outDir = "@OUT@"; bool dent = @DENT@, dark = @DARK@; System.IO.Directory.CreateDirectory(outDir);
var lib = AssetDatabase.LoadAssetAtPath<CarParty.Cars.CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
var ps = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var junk = new System.Collections.Generic.List<UnityEngine.Object>();
bool was = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; string log = "";
float oldRim = Shader.GetGlobalFloat("_CarRim"); Vector4 oldCol = Shader.GetGlobalVector("_MapRimColour"); 
try {
var cube = new Cubemap(128, TextureFormat.RGBAHalf, true); junk.Add(cube);
for (int f = 0; f < 6; f++) { var px = new Color[128*128]; for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) {
 float u = (x + .5f) / 64f - 1f, v = 1f - (y + .5f) / 64f; Vector3 d = f == 0 ? new Vector3(1, v, -u) : f == 1 ? new Vector3(-1, v, u) : f == 2 ? new Vector3(u, 1, -v) : f == 3 ? new Vector3(u, -1, v) : f == 4 ? new Vector3(u, v, 1) : new Vector3(-u, v, -1);
 d.Normalize(); Color c = d.y > 0 ? Color.Lerp(new Color(1.3f, 1.35f, 1.4f), new Color(.25f, .45f, .9f), Mathf.Pow(d.y, .5f)) : new Color(.2f, .21f, .23f); px[y * 128 + x] = c; } cube.SetPixels(px, (CubemapFace)f); } cube.Apply(true);
System.Func<string, GameObject> mk = n => { var g = new GameObject(n); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, ps); return g; };
var pr = mk("probe").AddComponent<ReflectionProbe>(); pr.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom; pr.customBakedTexture = cube; pr.size = Vector3.one * 60;
var sun = mk("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.transform.rotation = Quaternion.Euler(45, 120, 0); sun.shadows = LightShadows.None;
var cam = mk("cam").AddComponent<Camera>(); cam.scene = ps; cam.nearClipPlane = .1f; cam.farClipPlane = 200; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .62f, .55f);
var paint = Shader.Find("CarParty/Car Paint Damage"); var lamp = Shader.Find("CarParty/Car Lamp"); var trimS = Shader.Find("CarParty/Car Trim"); Shader.SetGlobalFloat("_CarRim", 1f); Shader.SetGlobalVector("_MapRimColour", new Vector4(.6f,.75f,.95f,1));
foreach (string file in "@CARS@".Split(',')) {
 CarParty.Cars.CarModelLibrary.Entry e = null; for (int i = 0; i < lib.Count; i++) if (lib[i].model && lib[i].model.name == file) e = lib[i];
 if (e == null) { log += file + ": not in the library; "; continue; }
 var car = UnityEngine.Object.Instantiate(e.model); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(car, ps); int verts = 0, tris = 0;
 car.transform.position = e.localPosition; car.transform.rotation = e.localRotation; car.transform.localScale = Vector3.one * e.scale;
 foreach (var r in car.GetComponentsInChildren<Renderer>(true)) {
  var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue; verts += mf.sharedMesh.vertexCount; tris += (int)(mf.sharedMesh.triangles.Length / 3);
  if (r.name.StartsWith("body_inner") || r.name.StartsWith("Reverse") || (dark && r.transform.parent && r.transform.parent.name == "LampRig")) { r.enabled = false; continue; }
  bool isLamp = r.transform.parent && r.transform.parent.name == "LampRig"; var ms = r.sharedMaterials;
  if (!isLamp) { var cp = UnityEngine.Object.Instantiate(mf.sharedMesh); junk.Add(cp); cp.SetUVs(3, new Vector2[cp.vertexCount]); if (dent) cp.RecalculateNormals(); mf.sharedMesh = cp; }
  for (int i = 0; i < ms.Length; i++) {
   if (isLamp) { var m = new Material(lamp); junk.Add(m); bool turn = r.name.StartsWith("Turn"), brake = r.name.StartsWith("Brake");
    m.SetColor("_BaseColor", (turn ? new Color(1, .5f, .05f) : brake ? new Color(1, .06f, .04f) : new Color(1, .92f, .8f)) * 2.5f); m.SetFloat("_Lens", turn || brake ? 1 : 0);
    var b = mf.sharedMesh.bounds; m.SetVector("_Hub", new Vector4(b.center.x, b.center.y, b.center.z, b.extents.magnitude)); ms[i] = m; }
   else if (ms[i] && ms[i].name.StartsWith("CarPaint")) { var m = new Material(ms[i]); junk.Add(m); m.shader = paint; m.SetColor("_BaseColor", new Color(.8f, .06f, .05f)); m.SetFloat("_Smoothness", .62f); ms[i] = m; }
   else if (ms[i] && !isLamp && ms[i].name.StartsWith("Trim")) { var src = ms[i]; var m = new Material(trimS); junk.Add(m); m.SetTexture("_BaseMap", src.GetTexture("_BaseMap")); m.SetColor("_BaseColor", src.GetColor("_BaseColor")); m.SetFloat("_Metallic", src.GetFloat("_Metallic")); m.SetFloat("_Smoothness", src.GetFloat("_Smoothness")); ms[i] = m; } }
  r.sharedMaterials = ms; }
 string[] names = { "rear", "front", "above", "quarter", "side", "tail" };
 Vector3[] from = { new Vector3(0, 2.7f, -6.2f), new Vector3(-3.4f, 1f, 4.6f), new Vector3(-3.6f, 2.4f, 4.4f), new Vector3(-3.4f, 1f, -3.4f), new Vector3(-4.5f, 1.15f, .3f), new Vector3(-2.3f, 2.3f, -4.6f) };
 Vector3[] at = { new Vector3(0, .45f, 0), new Vector3(-.1f, .5f, .2f), new Vector3(-.2f, .5f, .1f), new Vector3(-.5f, .5f, -.9f), new Vector3(0, .6f, 0), new Vector3(-.1f, .6f, -2f) }; float[] fov = { 26, 28, 32, 26, 34, 22 };
 for (int q = 0; q < 2; q++) for (int k = 0; k < 6; k++) { int w = q == 0 ? 480 : 960, h = q == 0 ? 270 : 540;
  var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.antiAliasing = q == 0 ? 1 : 4; cam.targetTexture = rt; cam.fieldOfView = fov[k]; cam.transform.position = from[k]; cam.transform.LookAt(at[k]); cam.Render(); cam.Render();
  RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(outDir + "/" + file + (dent ? "-dent" : "") + "_" + names[k] + (q == 0 ? "_small" : "") + ".png", t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t); }
 UnityEngine.Object.DestroyImmediate(car); log += file + " verts " + verts + " tris " + tris + "; "; }
} finally { Shader.SetGlobalFloat("_CarRim", oldRim); Shader.SetGlobalVector("_MapRimColour", oldCol);  ShaderUtil.allowAsyncCompilation = was; UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(ps); foreach (var o in junk) UnityEngine.Object.DestroyImmediate(o); }
return log;
