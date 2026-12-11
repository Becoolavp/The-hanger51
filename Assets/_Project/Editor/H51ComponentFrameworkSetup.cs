using System;
using System.Linq;
using Hanger51.AircraftFramework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hanger51.EditorTools
{
    public static class H51ComponentFrameworkSetup
    {
        private const string Source = "Assets/_Project/GeneratedAircraft/PipelineTest/PipelineTest.prefab";
        private const string Folder = "Assets/_Project/GeneratedAircraft/ComponentFrameworkTest";
        private const string Output = Folder + "/ComponentFrameworkTest.prefab";

        [MenuItem("Hanger 51/Aircraft Development/Step 188/Build Component Test Prefab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("Exit Play mode first."); return; }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (source == null) { Debug.LogError("Run Step 187 Blender Pipeline first: missing " + Source); return; }
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = PrefabUtility.InstantiatePrefab(source, preview) as GameObject;
                if (root == null) throw new InvalidOperationException("Could not instantiate Step 187 prefab.");
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "H51_ComponentFrameworkTest";
                var caps = root.GetComponentsInChildren<Transform>(true)
                    .Where(x => x.name == "H51_TestRemovableCap").ToArray();
                if (caps.Length != 1 || caps[0].GetComponent<MeshFilter>() == null)
                    throw new InvalidOperationException("Expected exactly one Step 187 removable cap.");
                var cap = caps[0];
                var installed = new GameObject("Mount_demo_fixture").transform;
                installed.SetParent(root.transform, false);
                installed.SetPositionAndRotation(cap.position, cap.rotation);
                var removed = new GameObject("RemovedPose_demo_fixture").transform;
                removed.SetParent(root.transform, false);
                removed.SetPositionAndRotation(cap.position + root.transform.up * 0.8f, cap.rotation);
                root.AddComponent<H51ComponentFrameworkDemo>().Configure(cap, installed, removed);
                if (!AssetDatabase.IsValidFolder(Folder))
                    AssetDatabase.CreateFolder("Assets/_Project/GeneratedAircraft", "ComponentFrameworkTest");
                if (PrefabUtility.SaveAsPrefabAsset(root, Output) == null)
                    throw new InvalidOperationException("Could not save component test prefab.");
                AssetDatabase.SaveAssets();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Output);
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("H51 Step 188: built " + Output + ". Place in an empty disposable scene, frame it, press Play, and select the fixture root in the Hierarchy.");
            }
            catch (Exception e) { Debug.LogError("H51 Step 188 build failed: " + e); }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        [MenuItem("Hanger 51/Aircraft Development/Step 188/Validate Component Framework")]
        public static void Validate()
        {
            int count = 0;
            void Check(bool condition, string label)
            {
                if (!condition) throw new InvalidOperationException(label);
                count++;
            }
            try
            {
                const string mount = H51ComponentFrameworkDemo.MountId;
                const string fastener = H51ComponentFrameworkDemo.Fastener;
                const string connector = H51ComponentFrameworkDemo.Connector;
                var a = H51ComponentFrameworkDemo.CreateAssembly();
                string serial = a.AddNewPart(H51ComponentFrameworkDemo.PartId);
                string wrong = a.AddNewPart(H51ComponentFrameworkDemo.WrongPartId);
                Check(serial != wrong, "unique serials");
                Check(!a.TryInstall(wrong, mount, out _), "incompatible part rejected");
                Check(a.TryInstall(serial, mount, out _), "compatible install");
                Check(!a.TryInstall(serial, mount, out _), "duplicate install rejected");
                Check(!a.IsMountReady(mount), "unsecured part not ready");
                Check(a.TrySetFastener(mount, fastener, true, out _), "secure");
                Check(a.TrySetConnector(mount, connector, true, out _), "connect");
                Check(a.IsMountReady(mount) && a.IsConnectorConnected(mount, connector), "ready");
                Check(!a.TryRemove(mount, out _), "secured removal blocked");
                Check(a.TryRecordUsage(serial, 2, 5, out _) && a.TrySetDamage(serial, "seal", .3f, out _), "condition");
                Check(!a.TryRecordUsage(serial, float.NaN, 1, out _), "non-finite usage rejected");
                Check(a.TrySetFastener(mount, fastener, false, out _), "release");
                Check(!a.TryRemove(mount, out _), "connected removal blocked");
                Check(a.TrySetConnector(mount, connector, false, out _), "disconnect");
                a.ServicePolicy = (op, m, subject) => op == "remove" ? "custom lock" : null;
                Check(!a.TryRemove(mount, out _), "custom policy veto");
                a.ServicePolicy = null;
                Check(a.TryRemove(mount, out _), "removal");
                Check(!a.IsMountReady(mount) && !a.IsConnectorConnected(mount, connector), "empty mount not ready");
                Check(a.TryInstall(serial, mount, out _), "reinstall");
                Check(a.ReadPart(serial).health == 95 && a.ReadPart(serial).hours == 2, "condition retained");
                var copy = a.ReadPart(serial);
                copy.health = 0;
                Check(a.ReadPart(serial).health == 95, "read snapshot cannot mutate state");
                var b = H51ComponentFrameworkDemo.CreateAssembly();
                Check(b.AssemblyId != a.AssemblyId, "fresh assembly identity");
                Check(b.TryRestoreJson(a.SaveJson(), out _), "snapshot restore");
                Check(b.AssemblyId == a.AssemblyId && b.ReadOccupant(mount) == serial &&
                    b.ReadPart(serial).damage.First(x => x.id == "seal").severity == .3f, "identity and damage retained");
                var invalid = JsonUtility.FromJson<H51AssemblySnapshot>(b.SaveJson());
                invalid.parts[1].serial = invalid.parts[0].serial;
                var before = b.SaveJson();
                Check(!b.TryRestoreJson(JsonUtility.ToJson(invalid), out _) && before == b.SaveJson(),
                    "invalid duplicate snapshot rejected atomically");
                // A wholly different definition/port/damage vocabulary works without editing the framework.
                var custom = new H51ComponentAssembly("fictional.other.variant",
                    new[] { new H51PartDefinition("custom.module", "custom.damage") },
                    new[] { new H51MountDefinition("custom.station", new[] { "custom.module" },
                        Array.Empty<string>(), new[] { "custom.port" }) });
                string other = custom.AddNewPart("custom.module");
                Check(custom.TryInstall(other, "custom.station", out _) &&
                    custom.TrySetConnector("custom.station", "custom.port", true, out _) &&
                    custom.TrySetDamage(other, "custom.damage", .6f, out _) &&
                    custom.IsMountReady("custom.station"), "new vocabulary works");
                Check(!custom.TryRestoreJson(a.SaveJson(), out _), "foreign aircraft snapshot rejected");
                Debug.Log("H51 Step 188 PASS: " + count + " component framework checks.");
            }
            catch (Exception e) { Debug.LogError("H51 Step 188 FAIL after " + count + " checks: " + e); }
        }
    }

    // Editor-only controls avoid runtime IMGUI input limitations with new Input System.
    [CustomEditor(typeof(H51ComponentFrameworkDemo))]
    public sealed class H51ComponentFrameworkDemoInspector : Editor
    {
        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;
        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                DrawDefaultInspector();
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Place one fixture in a disposable scene and press Play. Select the fixture root to use its test controls here.", MessageType.Info);
                return;
            }
            EditorGUILayout.Space();
            ((H51ComponentFrameworkDemo)target).DrawTestControls();
        }
    }
}
