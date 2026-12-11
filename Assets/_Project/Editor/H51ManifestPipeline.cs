using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hanger51.AircraftFramework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hanger51.EditorTools
{
    public sealed class H51ManifestPipeline : EditorWindow
    {
        private const string Menu = "Hanger 51/Aircraft Development/Step 190/";
        private const string Folder = "Assets/_Project/GeneratedAircraft/ManifestTest";
        private const string PrefabPath = Folder + "/ManifestTest.prefab";
        private const string ScenePath = Folder + "/ManifestTestVisual.unity";
        private const string SourceManifest = "Tools/Blender/PipelineTest.component.json";
        private const string Materials = "Assets/_Project/GeneratedAircraft/MaterialShowcase/";
        private Vector2 scroll;

        private static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && PrefabStageUtility.GetCurrentPrefabStage() == null;

        [MenuItem(Menu + "Open Manifest Test Controls")]
        public static void Open() => GetWindow<H51ManifestPipeline>("Manifest Test").Show();

        private static string ReadManifest() => File.ReadAllText(Path.Combine(
            Application.dataPath, "..", SourceManifest));

        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        private static Transform FindUnique(GameObject root, string name)
        {
            var found = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            Check(found.Length == 1, "Expected exactly one object named " + name);
            return found[0];
        }

        private static Material MaterialFor(string id)
        {
            // IDs, not user-provided paths. Custom assets can be added to this library.
            Check(id.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'), "Invalid material ID: " + id);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Materials + id + ".mat");
            Check(mat != null, "Missing material " + id + ". Run Step 189 Build Material Library.");
            return mat;
        }

        private static Transform Marker(Transform parent, string name, Vector3 pos, Quaternion rotation)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.SetPositionAndRotation(pos, rotation);
            return marker;
        }

        // Authoring offsets are Unity scene axes in meters, not imported FBX local axes.
        // The source may carry a 90-degree axis conversion and a 100x root scale.
        // Markers retain the resulting poses relative to the fixture after import.
        private static Vector3 Offset(Transform root, Vector3 meters) => meters;

        private static Transform Hardware(Transform parent, string id, Vector3 pos, bool fastener)
        {
            var hardware = new GameObject("Hardware_" + id).transform;
            hardware.SetPositionAndRotation(pos, Quaternion.identity);
            // Parent while preserving world position/rotation/scale, including FBX conversion.
            hardware.SetParent(parent, true);
            void Shape(PrimitiveType type, string name, Vector3 offset, Vector3 size, Material material)
            {
                var obj = GameObject.CreatePrimitive(type);
                obj.name = name;
                obj.transform.SetPositionAndRotation(pos + offset, Quaternion.identity);
                obj.transform.localScale = size;
                obj.GetComponent<Renderer>().sharedMaterial = material;
                // Diagnostic visuals only; no gameplay hitboxes until Step 191.
                var collider = obj.GetComponent<Collider>();
                if (collider != null) DestroyImmediate(collider);
                obj.transform.SetParent(hardware, true);
            }
            if (fastener)
            {
                Shape(PrimitiveType.Cylinder, "Bolt head", Vector3.up * .018f,
                    new Vector3(.075f,.018f,.075f), MaterialFor("Titanium"));
                Shape(PrimitiveType.Cylinder, "Bolt shaft", Vector3.down * .037f,
                    new Vector3(.029f,.039f,.029f), MaterialFor("BrushedAluminum"));
            }
            else
            {
                Shape(PrimitiveType.Cube, "Connector body", Vector3.zero,
                    new Vector3(.075f,.065f,.095f), MaterialFor("Titanium"));
                Shape(PrimitiveType.Cube, "Connector grip", Vector3.back * .045f,
                    new Vector3(.085f,.075f,.035f), MaterialFor("PaintedOlive"));
            }
            return hardware;
        }

        private static Vector3 ReleaseOffset(H51ManifestPoint point, bool fastener)
        {
            return point.releasedOffsetMeters.sqrMagnitude > .000001f ?
                point.releasedOffsetMeters : (fastener ? Vector3.up * .22f : Vector3.back * .24f);
        }

        internal static GameObject BuildInternal()
        {
            string json = ReadManifest();
            var manifest = H51AircraftManifest.Parse(json);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(manifest.sourcePrefab);
            Check(source != null, "Missing source prefab. Run Step 187 Blender Pipeline first.");
            H51MaterialPipeline.Build();
            // Validate all named meshes and material references before creating output.
            foreach (var mesh in manifest.meshes)
            {
                var node = FindUnique(source, mesh.objectName);
                Check(node.GetComponent<MeshFilter>()?.sharedMesh != null &&
                    node.GetComponent<MeshRenderer>() != null, "Missing mesh/renderer: " + mesh.objectName);
                MaterialFor(mesh.materialId);
            }
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/_Project/GeneratedAircraft", "ManifestTest");

            // A preview scene isolates all generated objects from the working world.
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = PrefabUtility.InstantiatePrefab(source, preview) as GameObject;
                Check(root != null, "Could not instantiate source prefab.");
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "H51_ManifestTest";
                foreach (var mesh in manifest.meshes)
                {
                    var node = FindUnique(root, mesh.objectName);
                    var renderer = node.GetComponent<MeshRenderer>();
                    var slots = renderer.sharedMaterials;
                    Check(slots.Length > 0, "No material slots on " + mesh.objectName);
                    // Schema 1 binds one material per mesh, preserving submesh count.
                    for (int i = 0; i < slots.Length; i++) slots[i] = MaterialFor(mesh.materialId);
                    renderer.sharedMaterials = slots;
                    if (node.GetComponent<Collider>() == null)
                    {
                        var bounds = node.GetComponent<MeshFilter>().sharedMesh.bounds;
                        var collider = node.gameObject.AddComponent<BoxCollider>();
                        collider.center = bounds.center; collider.size = bounds.size;
                    }
                }

                var markerRoot = Marker(root.transform, "H51_ManifestServicePoints", root.transform.position, root.transform.rotation);
                var bindings = new List<H51ManifestMountBinding>();
                foreach (var m in manifest.mounts)
                {
                    var visual = FindUnique(root, m.visualName);
                    var group = Marker(markerRoot, "Mount_" + m.id, visual.position, visual.rotation);
                    var installed = Marker(group, "InstalledPose", visual.position, visual.rotation);
                    var removed = Marker(group, "RemovedPose",
                        visual.position + Offset(root.transform, m.removalOffsetMeters), visual.rotation);
                    var points = new List<H51ManifestPointBinding>();
                    foreach (var p in m.fasteners.Concat(m.connectors))
                    {
                        bool fastener = m.fasteners.Any(x => x.id == p.id);
                        var pos = visual.position + Offset(root.transform, p.offsetMeters);
                        var marker = Marker(group, "Point_" + p.id, pos, Quaternion.identity);
                        var release = Marker(group, "Released_" + p.id,
                            pos + Offset(root.transform, ReleaseOffset(p, fastener)),
                            fastener ? Quaternion.Euler(0, 180, 25) : Quaternion.identity);
                        var hardware = Hardware(group, p.id, pos, fastener);
                        var clearanceOffset = p.clearanceOffsetMeters.sqrMagnitude > .000001f ?
                            p.clearanceOffsetMeters : ReleaseOffset(p, fastener);
                        var clearance = Marker(group, "Clearance_" + p.id,
                            pos + Offset(root.transform, clearanceOffset), marker.rotation);
                        points.Add(new H51ManifestPointBinding { id = p.id, marker = marker,
                            releasedPose = release, clearancePose = clearance, hardware = hardware });
                    }
                    bindings.Add(new H51ManifestMountBinding { id = m.id, visual = visual,
                        installedPose = installed, removedPose = removed, points = points.ToArray() });
                }
                var fixture = root.AddComponent<H51ManifestFixture>();
                fixture.Configure(json, bindings.ToArray());
                ValidatePrefab(root, manifest);
                Check(PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) != null, "Prefab save failed.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
            var result = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Check(result != null, "Could not reload generated prefab.");
            ValidatePrefab(result, manifest);
            return result;
        }

        private static void ValidatePrefab(GameObject root, H51AircraftManifest m)
        {
            var f = root.GetComponent<H51ManifestFixture>();
            Check(f != null && f.Bindings != null && f.Bindings.Length == m.mounts.Length,
                "Missing fixture or mount bindings.");
            foreach (var mesh in m.meshes)
            {
                var t = FindUnique(root, mesh.objectName);
                var renderer = t.GetComponent<MeshRenderer>();
                Check(renderer != null && renderer.sharedMaterials.Length > 0 &&
                    renderer.sharedMaterials.All(x => x == MaterialFor(mesh.materialId)) &&
                    t.GetComponent<Collider>() != null, "Invalid material or collider: " + mesh.objectName);
            }
            for (int i = 0; i < m.mounts.Length; i++)
            {
                var expected = m.mounts[i]; var b = f.Bindings[i];
                Check(b != null && b.id == expected.id && b.visual == FindUnique(root, expected.visualName) &&
                    b.installedPose != null && b.removedPose != null &&
                    b.installedPose.IsChildOf(root.transform) && b.removedPose.IsChildOf(root.transform),
                    "Invalid mount binding " + expected.id);
                Check(Vector3.Distance(b.visual.position, b.installedPose.position) < .002f &&
                    Vector3.Distance(b.removedPose.position - b.installedPose.position,
                        Offset(root.transform, expected.removalOffsetMeters)) < .002f,
                    "Invalid mount or removal pose (meter scale).");
                var points = expected.fasteners.Concat(expected.connectors).ToArray();
                Check(b.points != null && b.points.Length == points.Length, "Missing point bindings.");
                foreach (var p in points)
                {
                    var matches = b.points.Where(x => x != null && x.id == p.id).ToArray();
                    Check(matches.Length == 1 && matches[0].marker != null &&
                        matches[0].marker.IsChildOf(root.transform) &&
                        Vector3.Distance(matches[0].marker.position - b.installedPose.position,
                            Offset(root.transform, p.offsetMeters)) < .002f, "Invalid point: " + p.id);
                    var point = matches[0];
                    bool fastener = expected.fasteners.Any(x => x.id == p.id);
                    Check(point.hardware != null && point.releasedPose != null && point.clearancePose != null &&
                        point.hardware.IsChildOf(root.transform) && point.releasedPose.IsChildOf(root.transform) &&
                        point.hardware.GetComponentsInChildren<MeshRenderer>(true).Length >= 1 &&
                        Vector3.Distance(point.hardware.position, point.marker.position) < .002f &&
                        Vector3.Distance(point.releasedPose.position - point.marker.position,
                            Offset(root.transform, ReleaseOffset(p, fastener))) < .002f,
                        "Invalid visible hardware or release pose: " + p.id);
                }
            }
        }

        [MenuItem(Menu + "Build Manifest Test Prefab")]
        public static void Build()
        {
            if (!CanEdit()) return;
            try { var prefab = BuildInternal(); Selection.activeObject = prefab;
                Debug.Log("H51 Step 190: manifest prefab generated at " + PrefabPath); }
            catch (Exception e) { Debug.LogError("H51 Step 190 build failed: " + e); }
        }

        [MenuItem(Menu + "Validate Manifest Pipeline")]
        public static void Validate()
        {
            if (!CanEdit()) return;
            try
            {
                var json = ReadManifest();
                var m = H51AircraftManifest.Parse(json);
                var a = m.CreateAssembly();
                foreach (var mount in m.mounts)
                {
                    var serial = a.AddNewPart(mount.initialPartId);
                    Check(a.TryInstall(serial, mount.id, out _), "Install failed: " + mount.id);
                    foreach (var p in mount.fasteners)
                        Check(a.TrySetFastener(mount.id, p.id, true, out _), "Fastener failed: " + p.id);
                    foreach (var p in mount.connectors)
                        Check(a.TrySetConnector(mount.id, p.id, true, out _), "Connector failed: " + p.id);
                    Check(a.IsMountReady(mount.id), "Mount not ready.");
                    if (mount.fasteners.Length + mount.connectors.Length > 0)
                        Check(!a.TryRemove(mount.id, out _), "Secured part removed.");
                    foreach (var p in mount.fasteners)
                        Check(a.TrySetFastener(mount.id, p.id, false, out _), "Release failed.");
                    foreach (var p in mount.connectors)
                        Check(a.TrySetConnector(mount.id, p.id, false, out _), "Disconnect failed.");
                    Check(a.TryRemove(mount.id, out _), "Remove failed.");
                    var incompatible = m.parts.FirstOrDefault(p => !mount.acceptedPartIds.Contains(p.id));
                    if (incompatible != null)
                        Check(!a.TryInstall(a.AddNewPart(incompatible.id), mount.id, out _), "Incompatible part accepted.");
                    Check(a.TryInstall(serial, mount.id, out _), "Reinstall failed.");
                }
                var bad = H51AircraftManifest.Parse(json);
                bad.mounts[0].acceptedPartIds = new[] { "missing.definition" };
                bool rejected = false;
                try { bad.Validate(); } catch (ArgumentException) { rejected = true; }
                Check(rejected, "Invalid compatibility not rejected.");
                bad = H51AircraftManifest.Parse(json);
                bad.mounts = bad.mounts.Concat(new[] { bad.mounts[0] }).ToArray();
                rejected = false;
                try { bad.Validate(); } catch (ArgumentException) { rejected = true; }
                Check(rejected, "Duplicate mount not rejected.");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Check(prefab != null, "Build the manifest prefab first.");
                Check(prefab.GetComponent<H51ManifestFixture>()?.ManifestJson == json, "Manifest changed; rebuild prefab.");
                ValidatePrefab(prefab, m);
                Debug.Log("H51 Step 190 PASS: manifest, materials, service state, colliders, meter-scale poses and visible hardware validated.");
            }
            catch (Exception e) { Debug.LogError("H51 Step 190 validation failed: " + e); }
        }

        [MenuItem(Menu + "Launch Manifest Test World")]
        public static void Launch()
        {
            if (!CanEdit()) return;
            try
            {
                // Explicit launch regenerates only the reserved test prefab; existing scene stays untouched.
                var prefab = BuildInternal();
                if (!H51TestWorldNavigation.PrepareToOpenTest()) return;
                H51ManifestFixture fixture;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                {
                    var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    var found = Fixtures(scene);
                    Check(found.Length == 1, "Existing test scene must contain exactly one fixture.");
                    fixture = found[0];
                }
                else
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    var root = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
                    Check(root != null, "Could not place generated prefab.");
                    fixture = root.GetComponent<H51ManifestFixture>();
                    var rs = root.GetComponentsInChildren<Renderer>(true);
                    var b = rs[0].bounds;
                    foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
                    root.transform.position += new Vector3(-b.center.x, .02f-b.min.y, -b.center.z);
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    floor.name = "Test Floor"; floor.GetComponent<Renderer>().sharedMaterial = MaterialFor("DarkSteel");
                    var camera = new GameObject("Test Camera").AddComponent<Camera>();
                    camera.tag = "MainCamera"; camera.fieldOfView = 45;
                    // Frame the serviceable assembly rather than the calibration cube.
                    var cap = fixture.Bindings[0].visual.position;
                    var cube = FindUnique(root, "H51_CalibrationBlock").position;
                    var away = Vector3.ProjectOnPlane(cap - cube, Vector3.up).normalized;
                    if (away.sqrMagnitude < .01f) away = Vector3.right;
                    var target = cap + Vector3.up * .28f;
                    camera.transform.position = target + away * 1.3f + Vector3.back * 1.6f + Vector3.up * .95f;
                    camera.transform.LookAt(target);
                    camera.fieldOfView = 43;
                    var light = new GameObject("Test Sun").AddComponent<Light>();
                    light.type = LightType.Directional; light.intensity = 1.5f;
                    light.transform.rotation = Quaternion.Euler(48,-35,0);
                    var fill = new GameObject("Test Fill").AddComponent<Light>();
                    fill.type = LightType.Directional; fill.intensity = .85f;
                    fill.transform.rotation = Quaternion.Euler(40,140,0);
                    Check(EditorSceneManager.SaveScene(scene, ScenePath), "Test scene save failed.");
                }
                Selection.activeGameObject = fixture.gameObject;
                Open();
                EditorApplication.isPlaying = true;
            }
            catch (Exception e) { Debug.LogError("H51 Step 190 launch failed: " + e); }
        }

        private static H51ManifestFixture[] Fixtures(Scene scene) =>
            UnityEngine.Object.FindObjectsByType<H51ManifestFixture>(
                FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => f.gameObject.scene == scene).ToArray();

        private void OnInspectorUpdate() => Repaint();
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Manifest-driven component test", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!CanEdit()))
            {
                if (GUILayout.Button("Launch Manifest Test World")) { Launch(); return; }
                if (GUILayout.Button("Validate Manifest Pipeline")) Validate();
                if (GUILayout.Button("Return to Previous World")) { H51TestWorldNavigation.Return(); return; }
            }
            var found = Fixtures(SceneManager.GetActiveScene());
            if (found.Length != 1) { EditorGUILayout.HelpBox("Launch the dedicated test world.", MessageType.Info); return; }
            if (GUILayout.Button("Select Fixture")) Selection.activeGameObject = found[0].gameObject;
            if (!EditorApplication.isPlaying)
            { EditorGUILayout.HelpBox("Enter Play mode for live controls.", MessageType.Info); return; }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            found[0].DrawControls();
            EditorGUILayout.EndScrollView();
        }
    }
}
