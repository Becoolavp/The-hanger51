using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Hanger51.AircraftFramework
{
    [Serializable] public sealed class H51ManifestPointBinding
    { public string id; public Transform marker, releasedPose, clearancePose, hardware; }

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
        private readonly Dictionary<H51ManifestPointBinding,float> travel =
            new Dictionary<H51ManifestPointBinding,float>();
        // Optional presentation/ownership adapter, installed only by the Step 192 test.
        public Func<int,bool> ExternalPose { get; set; }
        public Func<int,bool> ExternalInstallAllowed { get; set; }
        public H51PartState ReadOriginalPart(int index) =>
            Ready && index >= 0 && index < serials.Length ? assembly.ReadPart(serials[index]) : null;
        public bool IsFastener(int index, string id) =>
            Ready && index >= 0 && index < manifest.mounts.Length &&
            manifest.mounts[index].fasteners.Any(p => p.id == id);
        public bool PointMotionComplete(int index, H51ManifestPointBinding point)
        {
            if (!Ready || point == null) return false;
            float goal = PointAttached(index,point.id) ? 0f : 1f;
            return travel.TryGetValue(point,out float t) && Mathf.Abs(t-goal) <= .001f;
        }
        public string ToolFor(int index, string id)
        {
            if (!Ready || string.IsNullOrEmpty(id)) return "";
            var m = manifest.mounts[index];
            return m.fasteners.Concat(m.connectors).FirstOrDefault(p => p.id == id)?.tool ?? "";
        }
        // Fictional bench load, not a real aircraft system or engineering law.
        public float DemoOutput(int index)
        {
            if (!Ready || !assembly.IsMountReady(bindings[index].id)) return 0;
            var part = ReadOriginalPart(index);
            float damage = part.damage.FirstOrDefault(d => d.id == "seal")?.severity ?? 0;
            return part.health * (1f - damage);
        }
        public void DemoSealDamage(int index)
        {
            if (Ready) Report(assembly.TrySetDamage(serials[index], "seal", .3f, out var r), r);
        }
        public string Message => message;
        public bool Ready => assembly != null;
        public bool Installed(int index) => Ready && assembly.ReadOccupant(bindings[index].id) == serials[index];
        public string Status(int index)
        {
            if (!Ready) return message;
            var p = assembly.ReadPart(serials[index]);
            return "Condition " + p.health.ToString("F0") + "% | " + p.hours.ToString("F1") +
                " h | " + (assembly.IsMountReady(bindings[index].id) ? "Ready" : "Not ready");
        }
        public bool PointAttached(int index, string id)
        {
            if (!Ready) return false;
            var s = assembly.ReadMount(bindings[index].id);
            return s.secured.Contains(id) || s.connected.Contains(id);
        }
        public string ActionLabel(int index, string pointId)
        {
            if (!Ready) return "Unavailable";
            if (string.IsNullOrEmpty(pointId)) return Installed(index) ? "Remove cap" : "Reinstall cap";
            var m = manifest.mounts[index];
            bool bolt = m.fasteners.Any(x => x.id == pointId);
            return (bolt ? (PointAttached(index, pointId) ? "Release " : "Secure ") :
                (PointAttached(index, pointId) ? "Disconnect " : "Connect ")) + pointId;
        }
        public bool Busy(int index)
        {
            if (!Ready) return true;
            var b = bindings[index];
            var goal = Installed(index) ? b.installedPose : b.removedPose;
            if (!(ExternalPose?.Invoke(index) ?? false) && Vector3.Distance(b.visual.position, goal.position) > .005f) return true;
            foreach (var p in b.points)
                if (travel.TryGetValue(p, out float t) &&
                    Mathf.Abs(t - (PointAttached(index,p.id) ? 0f : 1f)) > .001f) return true;
            return false;
        }
        public bool CanAct(int index, string pointId, out string reason)
        {
            reason = null;
            if (!Ready || index < 0 || index >= bindings.Length) { reason = "Fixture unavailable."; return false; }
            if (Busy(index)) { reason = "Wait for the current animation."; return false; }
            if (string.IsNullOrEmpty(pointId))
            {
                if (!Installed(index) && ExternalInstallAllowed != null && !ExternalInstallAllowed(index))
                { reason = "Equip the original part and use its mounting location."; return false; }
                var s = assembly.ReadMount(bindings[index].id);
                if (Installed(index) && (s.secured.Count > 0 || s.connected.Count > 0))
                { reason = "Release both retainers and disconnect first."; return false; }
            }
            else if (!Installed(index)) { reason = "Reinstall the cap first."; return false; }
            return true;
        }
        public bool Act(int index, string pointId, out string reason)
        {
            if (!CanAct(index, pointId, out reason)) { Report(false, reason); return false; }
            var m = manifest.mounts[index];
            bool result;
            if (string.IsNullOrEmpty(pointId))
                result = Installed(index) ? assembly.TryRemove(m.id, out reason) :
                    assembly.TryInstall(serials[index], m.id, out reason);
            else if (m.fasteners.Any(x => x.id == pointId))
                result = assembly.TrySetFastener(m.id, pointId, !PointAttached(index,pointId), out reason);
            else
                result = assembly.TrySetConnector(m.id, pointId, !PointAttached(index,pointId), out reason);
            Report(result, reason);
            return result;
        }
        public void DemoWear(int index)
        {
            if (Ready) Report(assembly.TryRecordUsage(serials[index], 2, 5, out var r), r);
        }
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
                if (!(ExternalPose?.Invoke(i) ?? false))
                {
                    b.visual.position = immediate ? target.position :
                        Vector3.MoveTowards(b.visual.position, target.position, Time.deltaTime * .7f);
                    b.visual.rotation = immediate ? target.rotation :
                        Quaternion.RotateTowards(b.visual.rotation, target.rotation, Time.deltaTime * 180f);
                }
                var state = assembly.ReadMount(b.id);
                foreach (var point in b.points)
                {
                    bool attached = state.secured.Contains(point.id) || state.connected.Contains(point.id);
                    float goal = attached ? 0f : 1f;
                    if (!travel.TryGetValue(point, out float t)) t = goal;
                    t = immediate ? goal : Mathf.MoveTowards(t, goal, Time.deltaTime / .85f);
                    travel[point] = t;
                    // Straight extraction to authored clearance, then lateral transfer.
                    // Reversing progress follows the exact same path in reverse.
                    var clear = point.clearancePose != null ? point.clearancePose : point.releasedPose;
                    if (t <= .55f)
                    {
                        point.hardware.position = Vector3.Lerp(point.marker.position, clear.position, t / .55f);
                        point.hardware.rotation = Quaternion.Slerp(point.marker.rotation, clear.rotation, t / .55f);
                    }
                    else
                    {
                        float lateral = (t - .55f) / .45f;
                        point.hardware.position = Vector3.Lerp(clear.position, point.releasedPose.position, lateral);
                        point.hardware.rotation = Quaternion.Slerp(clear.rotation, point.releasedPose.rotation, lateral);
                    }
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
                        Act(i, point.id, out _);
                }
                foreach (var point in m.connectors)
                {
                    bool connected = mount.connected.Contains(point.id);
                    if (GUILayout.Button((connected ? "Disconnect " : "Connect ") + point.id + " (" + point.tool + ")"))
                        Act(i, point.id, out _);
                }
                if (GUILayout.Button(Installed(i) ? "Remove " + m.visualName : "Install original part"))
                    Act(i, null, out _);
                if (GUILayout.Button("Simulate usage: +2 h, -5 health"))
                    DemoWear(i);
            }
            GUILayout.Label(message);
        }
    }
}
