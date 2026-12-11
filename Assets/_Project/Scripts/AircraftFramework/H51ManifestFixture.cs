using System;
using System.Linq;
using UnityEngine;

namespace Hanger51.AircraftFramework
{
    [Serializable] public sealed class H51ManifestPointBinding
    { public string id; public Transform marker, releasedPose, hardware; }

    [Serializable] public sealed class H51ManifestMountBinding
    {
        public string id;
        public Transform visual, installedPose, removedPose;
        public H51ManifestPointBinding[] points;
    }

    // Isolated manifest test adapter. State is owned by Step 188, never by the visual.
    // One authored initial visual per mount; physical inventory/part swapping comes later.
    [DisallowMultipleComponent]
    public sealed class H51ManifestFixture : MonoBehaviour
    {
        [SerializeField] private string manifestJson;
        [SerializeField] private H51ManifestMountBinding[] bindings;
        private H51AircraftManifest manifest;
        private H51ComponentAssembly assembly;
        private string[] serials;
        private string message = "Ready";
        public string ManifestJson => manifestJson;
        public H51ManifestMountBinding[] Bindings => bindings;
        public void Configure(string json, H51ManifestMountBinding[] configured)
        { manifestJson = json; bindings = configured; }

        private void Awake()
        {
            try
            {
                manifest = H51AircraftManifest.Parse(manifestJson);
                assembly = manifest.CreateAssembly();
                if (bindings == null || bindings.Length != manifest.mounts.Length)
                    throw new InvalidOperationException("Missing mount bindings.");
                serials = new string[bindings.Length];
                for (int i = 0; i < bindings.Length; i++)
                {
                    var b = bindings[i];
                    var m = manifest.mounts[i];
                    if (b == null || b.id != m.id || b.visual == null ||
                        b.installedPose == null || b.removedPose == null)
                        throw new InvalidOperationException("Invalid binding: " + m.id);
                    serials[i] = assembly.AddNewPart(m.initialPartId);
                    Require(assembly.TryInstall(serials[i], m.id, out var reason), reason);
                    foreach (var p in m.fasteners)
                        Require(assembly.TrySetFastener(m.id, p.id, true, out reason), reason);
                    foreach (var p in m.connectors)
                        Require(assembly.TrySetConnector(m.id, p.id, true, out reason), reason);
                }
                foreach (var binding in bindings)
                    if (binding.points == null || binding.points.Any(p => p == null ||
                        p.marker == null || p.releasedPose == null || p.hardware == null))
                        throw new InvalidOperationException("Rebuild Step 190 prefab for visible service hardware.");
                UpdatePoses(true);
            }
            catch (Exception e)
            {
                assembly = null;
                message = e.Message;
                Debug.LogError("H51 manifest fixture: " + e, this);
                enabled = false;
            }
        }

        private static void Require(bool ok, string reason)
        { if (!ok) throw new InvalidOperationException(reason); }
        private void Update() => UpdatePoses(false);
        private void UpdatePoses(bool immediate)
        {
            if (assembly == null) return;
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                var target = assembly.ReadOccupant(b.id) == serials[i] ? b.installedPose : b.removedPose;
                b.visual.position = immediate ? target.position :
                    Vector3.MoveTowards(b.visual.position, target.position, Time.deltaTime * .7f);
                b.visual.rotation = immediate ? target.rotation :
                    Quaternion.RotateTowards(b.visual.rotation, target.rotation, Time.deltaTime * 180f);
                var state = assembly.ReadMount(b.id);
                foreach (var point in b.points)
                {
                    bool attached = state.secured.Contains(point.id) || state.connected.Contains(point.id);
                    var pose = attached ? point.marker : point.releasedPose;
                    point.hardware.position = immediate ? pose.position :
                        Vector3.MoveTowards(point.hardware.position, pose.position, Time.deltaTime * .45f);
                    point.hardware.rotation = immediate ? pose.rotation :
                        Quaternion.RotateTowards(point.hardware.rotation, pose.rotation, Time.deltaTime * 360f);
                }
            }
        }

        private void Report(bool success, string reason)
        { message = success ? "OK" : "Blocked: " + reason; }

        // Called only by the editor diagnostic window, not a new gameplay input system.
        public void DrawControls()
        {
            if (assembly == null) { GUILayout.Label("Fixture unavailable: " + message); return; }
            GUILayout.Label(manifest.aircraftId);
            for (int i = 0; i < bindings.Length; i++)
            {
                var m = manifest.mounts[i];
                string serial = serials[i];
                var p = assembly.ReadPart(serial);
                var mount = assembly.ReadMount(m.id);
                GUILayout.Space(8);
                GUILayout.Label(m.id + " / " + p.definitionId);
                GUILayout.Label("Serial: " + serial);
                GUILayout.Label("Health: " + p.health.ToString("F1") + "% | Hours: " + p.hours.ToString("F1"));
                GUILayout.Label("Installed: " + (p.mountId == m.id) + " | Ready: " + assembly.IsMountReady(m.id));
                foreach (var point in m.fasteners)
                {
                    bool secured = mount.secured.Contains(point.id);
                    if (GUILayout.Button((secured ? "Release " : "Secure ") + point.id + " (" + point.tool + ")"))
                        Report(assembly.TrySetFastener(m.id, point.id, !secured, out var r), r);
                }
                foreach (var point in m.connectors)
                {
                    bool connected = mount.connected.Contains(point.id);
                    if (GUILayout.Button((connected ? "Disconnect " : "Connect ") + point.id + " (" + point.tool + ")"))
                        Report(assembly.TrySetConnector(m.id, point.id, !connected, out var r), r);
                }
                if (GUILayout.Button("Remove " + m.visualName))
                    Report(assembly.TryRemove(m.id, out var removeReason), removeReason);
                if (GUILayout.Button("Install original part"))
                    Report(assembly.TryInstall(serial, m.id, out var installReason), installReason);
                if (GUILayout.Button("Simulate usage: +2 h, -5 health"))
                    Report(assembly.TryRecordUsage(serial, 2, 5, out var useReason), useReason);
            }
            GUILayout.Label(message);
        }
    }
}
