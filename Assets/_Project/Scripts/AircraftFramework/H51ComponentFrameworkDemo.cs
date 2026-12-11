using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Fictional test fixture only. Do not attach to a production aircraft.
    [DisallowMultipleComponent]
    public sealed class H51ComponentFrameworkDemo : MonoBehaviour
    {
        public const string MountId = "demo.fixture.mount";
        public const string PartId = "demo.fixture.cap.v1";
        public const string WrongPartId = "demo.other.cap.v1";
        public const string Fastener = "demo.retainer";
        public const string Connector = "demo.signal";
        [SerializeField] private Transform cap, installedPose, removedPose;
        private H51ComponentAssembly assembly;
        private string serial, wrongSerial, message = "Ready";
        private bool customLock;
        private string SavePath => Path.Combine(Application.persistentDataPath, "H51_Step188_Demo.json");
        public void Configure(Transform visual, Transform installed, Transform removed)
        { cap = visual; installedPose = installed; removedPose = removed; }

        public static H51ComponentAssembly CreateAssembly()
        {
            return new H51ComponentAssembly("demo.fixture.v1",
                new[] { new H51PartDefinition(PartId, "seal", "surface"),
                        new H51PartDefinition(WrongPartId, "other") },
                new[] { new H51MountDefinition(MountId, new[] { PartId },
                    new[] { Fastener }, new[] { Connector }) });
        }

        private void Awake()
        {
            assembly = CreateAssembly();
            serial = assembly.AddNewPart(PartId);
            wrongSerial = assembly.AddNewPart(WrongPartId);
            assembly.TryInstall(serial, MountId, out _);
            assembly.TrySetFastener(MountId, Fastener, true, out _);
            assembly.TrySetConnector(MountId, Connector, true, out _);
            assembly.ServicePolicy = (op, mount, subject) =>
                customLock && op == "remove" ? "Custom fixture lock prevents removal." : null;
            UpdatePose(true);
        }

        private void Update() => UpdatePose(false);
        private void UpdatePose(bool immediate)
        {
            if (assembly == null || cap == null || installedPose == null || removedPose == null) return;
            var target = assembly.ReadOccupant(MountId) == serial ? installedPose : removedPose;
            cap.position = immediate ? target.position :
                Vector3.MoveTowards(cap.position, target.position, Time.deltaTime * 0.7f);
            cap.rotation = immediate ? target.rotation :
                Quaternion.RotateTowards(cap.rotation, target.rotation, Time.deltaTime * 180f);
        }

        private void Report(bool success, string reason)
        { message = success ? "OK" : "Blocked: " + reason; }

        private void OnGUI()
        {
            if (assembly == null) return;
            var p = assembly.ReadPart(serial);
            var m = assembly.ReadMount(MountId);
            if (p == null || m == null) return;
            GUILayout.BeginArea(new Rect(12, 12, 365, 520), GUI.skin.box);
            GUILayout.Label("H51 Step 188 — fictional component fixture");
            GUILayout.Label("Serial: " + serial);
            GUILayout.Label("Health: " + p.health.ToString("F1") + "% | hours: " + p.hours.ToString("F1"));
            GUILayout.Label("Seal damage: " + (p.damage.First(d => d.id == "seal").severity * 100).ToString("F0") + "%");
            GUILayout.Label("Mount: " + (p.mountId.Length == 0 ? "removed / local stock" : "installed"));
            bool fastened = m.secured.Contains(Fastener), connected = m.connected.Contains(Connector);
            GUILayout.Label("Fastener: " + fastened + " | Connector: " + connected);
            GUILayout.Label("Mechanical readiness: " + assembly.IsMountReady(MountId));
            // A demo-only, fictional function law; real aircraft supply their own.
            float output = assembly.IsMountReady(MountId) ?
                p.health * (1f - p.damage.First(d => d.id == "seal").severity) : 0f;
            GUILayout.Label("Fictional output: " + output.ToString("F1") + "%");
            if (GUILayout.Button(fastened ? "Release retainer" : "Secure retainer"))
                Report(assembly.TrySetFastener(MountId, Fastener, !fastened, out var r), r);
            if (GUILayout.Button(connected ? "Disconnect signal" : "Connect signal"))
                Report(assembly.TrySetConnector(MountId, Connector, !connected, out var r), r);
            customLock = GUILayout.Toggle(customLock, "Aircraft-specific removal lock");
            if (GUILayout.Button("Remove cap"))
                Report(assembly.TryRemove(MountId, out var r), r);
            if (GUILayout.Button("Install original cap"))
                Report(assembly.TryInstall(serial, MountId, out var r), r);
            if (GUILayout.Button("Try incompatible part"))
                Report(assembly.TryInstall(wrongSerial, MountId, out var r), r);
            if (GUILayout.Button("Simulate usage: +2 h, -5 health"))
                Report(assembly.TryRecordUsage(serial, 2, 5, out var r), r);
            if (GUILayout.Button("Simulate seal damage: 30%"))
                Report(assembly.TrySetDamage(serial, "seal", 0.3f, out var r), r);
            if (GUILayout.Button("Save fixture snapshot to local disk"))
            {
                try { File.WriteAllText(SavePath, assembly.SaveJson()); message = "Saved local fixture snapshot."; }
                catch (Exception e) { message = e.Message; }
            }
            if (GUILayout.Button("Load fixture snapshot"))
            {
                try
                {
                    // Check the demo's two required identities before touching live state.
                    string json = File.ReadAllText(SavePath);
                    var candidate = CreateAssembly();
                    if (!candidate.TryRestoreJson(json, out var r)) message = "Rejected: " + r;
                    else
                    {
                        var snapshot = JsonUtility.FromJson<H51AssemblySnapshot>(json);
                        var original = snapshot.parts.Where(x => x.definitionId == PartId).ToArray();
                        var wrong = snapshot.parts.Where(x => x.definitionId == WrongPartId).ToArray();
                        if (original.Length != 1 || wrong.Length != 1 || snapshot.parts.Count != 2)
                            message = "Snapshot is not this two-part fixture.";
                        else if (assembly.TryRestoreJson(json, out r))
                        { serial = original[0].serial; wrongSerial = wrong[0].serial; message = "Restored fixture identity and condition."; }
                        else message = "Rejected: " + r;
                    }
                }
                catch (Exception e) { message = e.Message; }
            }
            GUILayout.Label(message);
            GUILayout.EndArea();
        }
    }
}
