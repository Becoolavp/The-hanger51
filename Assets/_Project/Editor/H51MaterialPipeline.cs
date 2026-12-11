using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Hanger51.EditorTools
{
    // Material library with arbitrary named definitions; no aircraft-type assumptions.
    // The demonstration is deliberately isolated from existing aircraft assets.
    public static class H51MaterialPipeline
    {
        private const string Root = "Hanger 51/Aircraft Development/Step 189/";
        private const string Folder = "Assets/_Project/GeneratedAircraft/MaterialShowcase";
        private const string ScenePath = Folder + "/MaterialShowcase.unity";
        private const int Size = 128;

        public sealed class Surface
        {
            public string Id { get; }
            public Color Color { get; }
            public float Metallic { get; }
            public float Smoothness { get; }
            public float Grain { get; }
            public bool Glass { get; }
            public Surface(string id, Color color, float metallic, float smoothness, float grain, bool glass = false)
            {
                if (string.IsNullOrWhiteSpace(id) || id.Any(c => !(char.IsLetterOrDigit(c) || c == '_' || c == '-')))
                    throw new ArgumentException("Material ID must be a safe asset name.");
                Id = id; Color = color; Metallic = Mathf.Clamp01(metallic);
                Smoothness = Mathf.Clamp01(smoothness); Grain = Mathf.Clamp01(grain); Glass = glass;
            }
        }

        private static readonly Surface[] Samples = {
            new Surface("BrushedAluminum", new Color(.73f,.76f,.79f), .92f,.62f,.16f),
            new Surface("DarkSteel", new Color(.35f,.38f,.41f), .88f,.40f,.10f),
            new Surface("Titanium", new Color(.57f,.54f,.49f), .85f,.53f,.12f),
            new Surface("Rubber", new Color(.055f,.06f,.065f), 0,.22f,.23f),
            new Surface("PaintedOlive", new Color(.23f,.29f,.17f), 0,.43f,.07f),
            new Surface("PaintedBlack", new Color(.075f,.08f,.085f), 0,.40f,.09f),
            new Surface("Glass", new Color(.64f,.81f,.88f,.27f), 0,.96f,0,true)
        };

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/GeneratedAircraft"))
                AssetDatabase.CreateFolder("Assets/_Project", "GeneratedAircraft");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/_Project/GeneratedAircraft", "MaterialShowcase");
        }

        private static Shader Lit()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader not available.");
            return shader;
        }

        // Generated, tileable albedo. Stable deterministic hash; no third-party texture licenses.
        private static float Noise(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h & 65535u) / 65535f;
            }
        }
        private static Texture2D CreateTexture(Surface s)
        {
            var path = Folder + "/" + s.Id + "_Albedo.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing; // preserve hand-authored edits
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true, false);
            tex.name = s.Id + "_Albedo";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float noise = s.Metallic > .5f ?
                        .78f * Noise(0, y) + .22f * Noise(x, y) : Noise(x, y);
                    float tone = 1f - s.Grain * (1f - noise);
                    pixels[y * Size + x] = new Color(tone, tone, tone, 1);
                }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        public static Material GetOrCreate(Surface s)
        {
            EnsureFolder();
            var path = Folder + "/" + s.Id + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var m = new Material(Lit()) { name = s.Id };
            m.SetColor("_BaseColor", s.Color);
            m.SetFloat("_Metallic", s.Metallic);
            m.SetFloat("_Smoothness", s.Smoothness);
            if (!s.Glass)
            {
                m.SetTexture("_BaseMap", CreateTexture(s));
                m.SetTextureScale("_BaseMap", Vector2.one * 3);
            }
            else
            {
                // URP transparent alpha blend; no physical refraction or optical simulation.
                m.SetFloat("_Surface", 1);
                m.SetFloat("_Blend", 0);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static bool InEditMode()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                PrefabStageUtility.GetCurrentPrefabStage() == null) return true;
            Debug.LogWarning("H51 Step 189: exit Play/Prefab mode and finish compilation first.");
            return false;
        }

        [MenuItem(Root + "Build Material Library")]
        public static void Build()
        {
            if (!InEditMode()) return;
            try { foreach (var s in Samples) GetOrCreate(s); AssetDatabase.SaveAssets();
                Debug.Log("H51 Step 189: 7 material assets ready. Existing assets were preserved."); }
            catch (Exception e) { Debug.LogError("H51 Step 189 build: " + e); }
        }

        private static Material MaterialFor(string id) =>
            AssetDatabase.LoadAssetAtPath<Material>(Folder + "/" + id + ".mat");

        private static GameObject Shape(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name; obj.transform.position = pos; obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        [MenuItem(Root + "Launch Material Test World")]
        public static void Launch()
        {
            if (!InEditMode()) return;
            try
            {
                foreach (var s in Samples) GetOrCreate(s);
                AssetDatabase.SaveAssets();
                if (!H51TestWorldNavigation.PrepareToOpenTest()) return;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                else
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    Shape(PrimitiveType.Plane, "Showcase floor", Vector3.zero,
                        new Vector3(1.6f,1,1), MaterialFor("PaintedOlive"));
                    for (int i = 0; i < Samples.Length; i++)
                    {
                        float x = (i - 3) * 1.55f;
                        var s = Samples[i];
                        var material = MaterialFor(s.Id);
                        Shape(PrimitiveType.Cube, s.Id + " plinth", new Vector3(x,.15f,0),
                            new Vector3(1.25f,.3f,1.2f), MaterialFor("DarkSteel"));
                        Shape(PrimitiveType.Sphere, s.Id + " curved sample", new Vector3(x,.89f,0),
                            Vector3.one * 1.12f, material);
                        Shape(PrimitiveType.Cube, s.Id + " flat sample", new Vector3(x,.62f,1.05f),
                            new Vector3(1.1f,.64f,.24f), material);
                        var label = new GameObject(s.Id + " label").AddComponent<TextMesh>();
                        label.transform.position = new Vector3(x,.25f,1.45f);
                        label.transform.rotation = Quaternion.identity;
                        label.anchor = TextAnchor.MiddleCenter;
                        label.alignment = TextAlignment.Center;
                        label.characterSize = .08f; label.fontSize = 48;
                        label.color = Color.white; label.text = s.Id;
                    }
                    var camera = new GameObject("Showcase camera").AddComponent<Camera>();
                    camera.tag = "MainCamera"; camera.fieldOfView = 52;
                    camera.clearFlags = CameraClearFlags.Skybox;
                    camera.transform.position = new Vector3(0,5.5f,11.8f);
                    camera.transform.LookAt(new Vector3(0,.5f,0));
                    // TextMesh front faces local -Z; camera looks from +Z.
                    foreach (var label in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                        label.transform.rotation = Quaternion.Euler(0,180,0);
                    var light = new GameObject("Key light").AddComponent<Light>();
                    light.type = LightType.Directional; light.intensity = 1.7f;
                    light.transform.rotation = Quaternion.Euler(45,-35,0);
                    var fill = new GameObject("Fill light").AddComponent<Light>();
                    fill.type = LightType.Directional; fill.intensity = .65f;
                    fill.transform.rotation = Quaternion.Euler(25,145,0);
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(.45f,.47f,.5f);
                    if (!EditorSceneManager.SaveScene(scene, ScenePath))
                        throw new InvalidOperationException("Showcase scene could not be saved.");
                }
                Debug.Log("H51 Step 189: material showcase ready. Stop Play and use Return to Previous World when done.");
                EditorApplication.isPlaying = true;
            }
            catch (Exception e) { Debug.LogError("H51 Step 189 launch: " + e); }
        }

        [MenuItem(Root + "Validate Material Library")]
        public static void Validate()
        {
            if (!InEditMode()) return;
            int count = 0;
            try
            {
                foreach (var s in Samples)
                {
                    var m = MaterialFor(s.Id);
                    if (m == null || m.shader != Lit()) throw new InvalidOperationException("Missing URP material " + s.Id);
                    if (!s.Glass && m.GetTexture("_BaseMap") == null)
                        throw new InvalidOperationException("Missing texture " + s.Id);
                    if (s.Glass && (m.renderQueue < 3000 || m.GetFloat("_ZWrite") != 0 ||
                        !m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")))
                        throw new InvalidOperationException("Glass transparency settings invalid.");
                    count++;
                }
                Debug.Log("H51 Step 189 PASS: " + count + " material assets validated. Visual inspection still required.");
            }
            catch (Exception e) { Debug.LogError("H51 Step 189 FAIL after " + count + " materials: " + e); }
        }
    }
}
