using System;
using System.Linq;
using Hanger51.AircraftFramework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hanger51.EditorTools
{
    // Opt-in test workflow. No scene edits or spawning on import/startup.
    public sealed class H51ComponentTestWindow : EditorWindow
    {
        private const string Root = "Hanger 51/Aircraft Development/Step 188/";
        private const string Folder = "Assets/_Project/GeneratedAircraft/ComponentFrameworkTest";
        private const string PrefabPath = Folder + "/ComponentFrameworkTest.prefab";
        private const string TestScenePath = Folder + "/ComponentFrameworkTestScene.unity";
        private Vector2 scroll;

        [MenuItem(Root + "Open Component Test Controls")]
        public static void Open()
        {
            GetWindow<H51ComponentTestWindow>("Component Test").Show();
        }

        // Match only actual scene instances, not project prefab assets.
        private static H51ComponentFrameworkDemo[] FindFixtures(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return Array.Empty<H51ComponentFrameworkDemo>();
            return UnityEngine.Object.FindObjectsByType<H51ComponentFrameworkDemo>(
                FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(x => x.gameObject.scene == scene).ToArray();
        }

        private static bool CanEditScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            { Debug.LogWarning("H51: exit Play mode and allow compilation to finish."); return false; }
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            { Debug.LogWarning("H51: exit Prefab Mode first."); return false; }
            return true;
        }

        private static GameObject GetOrBuildPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                H51ComponentFrameworkSetup.Build();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }
            if (prefab == null || prefab.GetComponent<H51ComponentFrameworkDemo>() == null)
                throw new InvalidOperationException("Missing or invalid Step 188 prefab. Run the Step 187 Blender Pipeline first, then Build Component Test Prefab.");
            return prefab;
        }

        private static Bounds WorldBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Fixture has no renderers.");
            var bounds = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        private static H51ComponentFrameworkDemo Place(GameObject prefab, Scene scene, Vector3 ground, bool undo)
        {
            var obj = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (obj == null) throw new InvalidOperationException("Could not instantiate the test prefab.");
            try
            {
                obj.name = "H51_ComponentFrameworkTest";
                // Use world bounds, not FBX child-local sizes. Imported roots may carry
                // a conversion scale even when the calibration cube is correct.
                var b = WorldBounds(obj);
                obj.transform.position += ground - new Vector3(b.center.x, b.min.y, b.center.z);
                obj.transform.position += Vector3.up * .02f;
                if (undo) Undo.RegisterCreatedObjectUndo(obj, "Place H51 component test");
                EditorSceneManager.MarkSceneDirty(scene);
                return obj.GetComponent<H51ComponentFrameworkDemo>();
            }
            catch
            {
                DestroyImmediate(obj);
                throw;
            }
        }

        private static void Focus(H51ComponentFrameworkDemo fixture)
        {
            if (fixture == null) return;
            Selection.activeGameObject = fixture.gameObject;
            EditorGUIUtility.PingObject(fixture.gameObject);
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.FrameSelected();
            Open();
        }

        [MenuItem(Root + "Place or Select Test in Current World")]
        public static void PlaceInWorld()
        {
            if (!CanEditScene()) return;
            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid() || !scene.isLoaded)
                    throw new InvalidOperationException("Open an ordinary scene first.");
                var existing = FindFixtures(scene);
                if (existing.Length > 1)
                    throw new InvalidOperationException("Multiple Step 188 fixtures already exist in this scene. Keep only one before testing.");
                if (existing.Length == 1)
                {
                    Focus(existing[0]);
                    Debug.Log("H51 Step 188: selected existing fixture; no duplicate created.");
                    return;
                }
                var prefab = GetOrBuildPrefab();
                var view = SceneView.lastActiveSceneView;
                Vector3 point = view != null ? view.pivot : Vector3.zero;
                // Search near the editor view's pivot. Prefer an upward-facing collider
                // within this scene; otherwise place at the pivot and let the user adjust.
                var hits = Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 2000f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var hit = hits.Where(h => h.collider.gameObject.scene == scene && h.normal.y > .65f)
                    .OrderBy(h => h.distance).FirstOrDefault();
                if (hit.collider != null) point.y = hit.point.y;
                else Debug.LogWarning("H51: no suitable ground collider below Scene view pivot; using pivot height.");
                var fixture = Place(prefab, scene, point, true);
                Focus(fixture);
                Debug.Log("H51 Step 188: placed fixture near Scene view pivot in " + scene.name +
                    ". Scene not saved automatically; Undo removes the new object.");
            }
            catch (Exception e) { Debug.LogError("H51 Step 188 world placement failed: " + e); }
        }

        [MenuItem(Root + "Launch Ready-to-Play Test World")]
        public static void Launch()
        {
            if (!CanEditScene()) return;
            try
            {
                // Build/validate the source before asking to leave the user's scene.
                var prefab = GetOrBuildPrefab();
                if (!H51TestWorldNavigation.PrepareToOpenTest()) return;
                // Generate a separate scene only once. Never overwrite a user-edited scene.
                Scene scene;
                H51ComponentFrameworkDemo fixture;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) != null)
                {
                    scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
                    var existing = FindFixtures(scene);
                    if (existing.Length != 1 || !existing[0].gameObject.activeInHierarchy)
                        throw new InvalidOperationException("Test scene must contain one active Step 188 fixture. Fix it or remove the generated test scene asset and launch again.");
                    fixture = existing[0];
                }
                else
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    ground.name = "Test Floor";
                    ground.transform.localScale = Vector3.one * 1.5f;
                    fixture = Place(prefab, scene, Vector3.zero, false);
                    var b = WorldBounds(fixture.gameObject);
                    var target = b.center + Vector3.up * .2f;
                    var camera = new GameObject("Test Camera").AddComponent<Camera>();
                    camera.tag = "MainCamera";
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(.16f, .20f, .25f);
                    camera.fieldOfView = 45;
                    float distance = Mathf.Max(4f, b.size.magnitude * 1.8f);
                    camera.transform.position = target + new Vector3(1.2f, .8f, -1.6f).normalized * distance;
                    camera.transform.LookAt(target);
                    var light = new GameObject("Test Sun").AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = 1.3f;
                    light.transform.rotation = Quaternion.Euler(45, -35, 0);
                    if (!EditorSceneManager.SaveScene(scene, TestScenePath))
                        throw new InvalidOperationException("Could not save isolated generated test scene.");
                }
                Focus(fixture);
                Debug.Log("H51 Step 188: test world ready. Use the Component Test window while playing.");
                // Explicitly requested by the Launch command, not an automatic startup hook.
                EditorApplication.isPlaying = true;
            }
            catch (Exception e) { Debug.LogError("H51 Step 188 test launch failed: " + e); }
        }

        private void OnInspectorUpdate() => Repaint();

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Hanger 51 — Component Test", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("Launch Ready-to-Play Test World")) { Launch(); return; }
                if (GUILayout.Button("Place or Select Test in Current World")) { PlaceInWorld(); return; }
                if (GUILayout.Button("Return to Previous World")) { H51TestWorldNavigation.Return(); return; }
                if (GUILayout.Button("Run 26 Framework Checks")) H51ComponentFrameworkSetup.Validate();
            }
            var scene = SceneManager.GetActiveScene();
            var fixtures = FindFixtures(scene);
            if (fixtures.Length != 1)
            {
                EditorGUILayout.HelpBox(fixtures.Length == 0 ?
                    "No fixture in the active scene. Use either setup button above." :
                    "More than one fixture in the active scene. Keep one to avoid ambiguous testing.", MessageType.Info);
                return;
            }
            var fixture = fixtures[0];
            if (GUILayout.Button("Select / Frame Fixture Root"))
            {
                Selection.activeGameObject = fixture.gameObject;
                if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            }
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Fixture ready. Enter Play mode for live test controls.", MessageType.Info);
                return;
            }
            if (!fixture.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox("Fixture is inactive. Enable its root and demo component.", MessageType.Warning);
                return;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            fixture.DrawTestControls();
            EditorGUILayout.EndScrollView();
        }
    }
}
