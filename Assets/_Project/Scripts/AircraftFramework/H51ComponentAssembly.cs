using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Definitions are authored per aircraft/variant. No fixed list of component,
    // connector, damage, tool, or aircraft types is imposed by this layer.
    public sealed class H51PartDefinition
    {
        public string Id { get; }
        public IReadOnlyList<string> DamageChannels { get; }
        public H51PartDefinition(string id, params string[] damageChannels)
        {
            Id = H51ComponentAssembly.RequireId(id);
            DamageChannels = Array.AsReadOnly(H51ComponentAssembly.UniqueIds(damageChannels));
        }
    }

    public sealed class H51MountDefinition
    {
        public string Id { get; }
        public IReadOnlyList<string> AcceptedPartIds { get; }
        public IReadOnlyList<string> Fasteners { get; }
        public IReadOnlyList<string> Connectors { get; }
        public H51MountDefinition(string id, string[] acceptedPartIds, string[] fasteners, string[] connectors)
        {
            Id = H51ComponentAssembly.RequireId(id);
            AcceptedPartIds = Array.AsReadOnly(H51ComponentAssembly.UniqueIds(acceptedPartIds));
            Fasteners = Array.AsReadOnly(H51ComponentAssembly.UniqueIds(fasteners));
            Connectors = Array.AsReadOnly(H51ComponentAssembly.UniqueIds(connectors));
            if (AcceptedPartIds.Count == 0) throw new ArgumentException("Mount must accept at least one definition.");
        }
    }

    [Serializable] public sealed class H51DamageState { public string id; public float severity; }
    [Serializable] public sealed class H51PartState
    {
        public string serial, definitionId, mountId;
        public float health = 100f, hours;
        public List<H51DamageState> damage = new List<H51DamageState>();
    }
    [Serializable] public sealed class H51MountState
    {
        public string id;
        public List<string> secured = new List<string>();
        public List<string> connected = new List<string>();
    }
    [Serializable] public sealed class H51AssemblySnapshot
    {
        public int schema;
        public string aircraftDefinitionId, assemblyId;
        public List<H51PartState> parts = new List<H51PartState>();
        public List<H51MountState> mounts = new List<H51MountState>();
    }

    // Single owner of state for one aircraft/assembly. Unmounted parts remain in
    // this owner's local stock until a later inventory transfer adapter is built.
    // Visuals and system modules consume snapshots; they never own installation state.
    public sealed class H51ComponentAssembly
    {
        private readonly Dictionary<string, H51PartDefinition> parts;
        private readonly Dictionary<string, H51MountDefinition> mounts;
        private readonly string aircraftId;
        private H51AssemblySnapshot state;
        // Optional aircraft-specific veto. Arguments: operation, mount ID, point/serial ID.
        // Return null/empty to allow. Policy must be side-effect free, on Unity main thread.
        public Func<string, string, string, string> ServicePolicy { get; set; }
        public string AssemblyId => state.assemblyId;

        public H51ComponentAssembly(string aircraftDefinitionId,
            IEnumerable<H51PartDefinition> partDefinitions, IEnumerable<H51MountDefinition> mountDefinitions)
        {
            aircraftId = RequireId(aircraftDefinitionId);
            parts = partDefinitions.ToDictionary(x => x.Id, StringComparer.Ordinal);
            mounts = mountDefinitions.ToDictionary(x => x.Id, StringComparer.Ordinal);
            foreach (var mount in mounts.Values)
                foreach (var id in mount.AcceptedPartIds)
                    if (!parts.ContainsKey(id)) throw new ArgumentException("Unknown accepted part: " + id);
            state = new H51AssemblySnapshot {
                schema = 1, aircraftDefinitionId = aircraftId, assemblyId = Guid.NewGuid().ToString("N"),
                mounts = mounts.Keys.Select(id => new H51MountState { id = id }).ToList()
            };
        }

        internal static string RequireId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                throw new ArgumentException("ID must be nonempty, without surrounding whitespace.");
            return id;
        }
        internal static string[] UniqueIds(string[] ids)
        {
            var result = (ids ?? Array.Empty<string>()).Select(RequireId).ToArray();
            if (result.Distinct(StringComparer.Ordinal).Count() != result.Length)
                throw new ArgumentException("Duplicate definition ID.");
            return result;
        }
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool Fail(string message, out string reason) { reason = message; return false; }
        private H51PartState Part(string serial) => state.parts.FirstOrDefault(p => p.serial == serial);
        private H51PartState Occupant(string mount) => string.IsNullOrEmpty(mount) ? null : state.parts.FirstOrDefault(p => p.mountId == mount);
        private H51MountState Mount(string id) => state.mounts.FirstOrDefault(m => m.id == id);
        private bool Allowed(string op, string mount, string subject, out string reason)
        {
            reason = ServicePolicy?.Invoke(op, mount, subject);
            return string.IsNullOrEmpty(reason);
        }

        public string AddNewPart(string definitionId, float health = 100f)
        {
            if (definitionId == null || !parts.TryGetValue(definitionId, out var def))
                throw new ArgumentException("Unknown part definition.");
            if (!Finite(health) || health < 0 || health > 100) throw new ArgumentOutOfRangeException(nameof(health));
            string serial = Guid.NewGuid().ToString("N");
            state.parts.Add(new H51PartState {
                serial = serial, definitionId = definitionId, mountId = "", health = health,
                damage = def.DamageChannels.Select(id => new H51DamageState { id = id }).ToList()
            });
            return serial;
        }

        public bool TryInstall(string serial, string mountId, out string reason)
        {
            var p = Part(serial);
            var m = Mount(mountId);
            if (p == null || m == null) return Fail("Unknown part or mount.", out reason);
            if (!string.IsNullOrEmpty(p.mountId)) return Fail("Part is already installed.", out reason);
            if (Occupant(mountId) != null) return Fail("Mount is occupied.", out reason);
            if (!mounts[mountId].AcceptedPartIds.Contains(p.definitionId))
                return Fail("Incompatible part definition.", out reason);
            if (m.secured.Count != 0 || m.connected.Count != 0)
                return Fail("Empty mount has invalid service state.", out reason);
            if (!Allowed("install", mountId, serial, out reason)) return false;
            p.mountId = mountId;
            return true;
        }

        public bool TryRemove(string mountId, out string reason)
        {
            var p = Occupant(mountId);
            var m = Mount(mountId);
            if (m == null || p == null) return Fail("Mount is empty or unknown.", out reason);
            if (m.secured.Count != 0 || m.connected.Count != 0)
                return Fail("Release all fasteners and connectors first.", out reason);
            if (!Allowed("remove", mountId, p.serial, out reason)) return false;
            p.mountId = "";
            return true;
        }

        public bool TrySetFastener(string mountId, string id, bool secured, out string reason)
            => SetPoint(mountId, id, secured, false, out reason);
        public bool TrySetConnector(string mountId, string id, bool connected, out string reason)
            => SetPoint(mountId, id, connected, true, out reason);

        private bool SetPoint(string mountId, string id, bool value, bool connector, out string reason)
        {
            var m = Mount(mountId);
            if (m == null || Occupant(mountId) == null) return Fail("Install a part first.", out reason);
            var def = mounts[mountId];
            var valid = connector ? def.Connectors : def.Fasteners;
            if (!valid.Contains(id)) return Fail("Unknown service point.", out reason);
            var list = connector ? m.connected : m.secured;
            if (list.Contains(id) == value) { reason = null; return true; }
            string op = connector ? (value ? "connect" : "disconnect") : (value ? "secure" : "release");
            if (!Allowed(op, mountId, id, out reason)) return false;
            if (value) list.Add(id); else list.Remove(id);
            return true;
        }

        // Readiness is mechanical/connection state, NOT a universal failure law.
        // Aircraft-specific system code decides whether and how the part functions.
        public bool IsMountReady(string mountId)
        {
            var m = Mount(mountId);
            return m != null && Occupant(mountId) != null &&
                m.secured.Count == mounts[mountId].Fasteners.Count &&
                m.connected.Count == mounts[mountId].Connectors.Count;
        }
        public bool IsConnectorConnected(string mountId, string connectorId)
        {
            var m = Mount(mountId);
            return m != null && Occupant(mountId) != null && m.connected.Contains(connectorId);
        }

        // Callers choose their own wear/failure laws. Nothing here predicts a real
        // aircraft component's service life or physical response to damage.
        public bool TryRecordUsage(string serial, float hours, float healthLoss, out string reason)
        {
            var p = Part(serial);
            if (p == null || !Finite(hours) || hours < 0 || !Finite(healthLoss) || healthLoss < 0 ||
                !Finite(p.hours + hours)) return Fail("Invalid part or usage.", out reason);
            p.hours += hours;
            p.health = Mathf.Max(0, p.health - healthLoss);
            reason = null;
            return true;
        }
        public bool TrySetDamage(string serial, string channel, float severity, out string reason)
        {
            var d = Part(serial)?.damage.FirstOrDefault(x => x.id == channel);
            if (d == null || !Finite(severity) || severity < 0 || severity > 1)
                return Fail("Unknown damage channel or severity outside 0..1.", out reason);
            d.severity = severity;
            reason = null;
            return true;
        }

        public H51PartState ReadPart(string serial)
        {
            var p = Part(serial);
            return p == null ? null : JsonUtility.FromJson<H51PartState>(JsonUtility.ToJson(p));
        }
        public H51MountState ReadMount(string mountId)
        {
            var m = Mount(mountId);
            return m == null ? null : JsonUtility.FromJson<H51MountState>(JsonUtility.ToJson(m));
        }
        public string ReadOccupant(string mountId) => Mount(mountId) == null ? null : Occupant(mountId)?.serial;
        public string SaveJson() => JsonUtility.ToJson(state, true);

        // Validate into a separate candidate before replacing live state.
        // Version migrations and a global save/inventory registry are future adapters.
        public bool TryRestoreJson(string json, out string reason)
        {
            try
            {
                var c = JsonUtility.FromJson<H51AssemblySnapshot>(json);
                if (c == null || c.schema != 1 || c.aircraftDefinitionId != aircraftId ||
                    !Guid.TryParseExact(c.assemblyId, "N", out _) || c.parts == null || c.mounts == null)
                    return Fail("Invalid schema or aircraft identity.", out reason);
                if (c.mounts.Count != mounts.Count) return Fail("Mount set differs from definition.", out reason);
                var seenMounts = new HashSet<string>(StringComparer.Ordinal);
                var seenSerials = new HashSet<string>(StringComparer.Ordinal);
                var occupied = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in c.parts)
                {
                    if (p == null || !Guid.TryParseExact(p.serial, "N", out _) || !seenSerials.Add(p.serial) ||
                        p.definitionId == null || !parts.TryGetValue(p.definitionId, out var def) ||
                        p.mountId == null || !Finite(p.health) || p.health < 0 || p.health > 100 ||
                        !Finite(p.hours) || p.hours < 0 || p.damage == null ||
                        p.damage.Count != def.DamageChannels.Count)
                        return Fail("Invalid or duplicate part.", out reason);
                    var channels = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var d in p.damage)
                        if (d == null || !def.DamageChannels.Contains(d.id) || !channels.Add(d.id) ||
                            !Finite(d.severity) || d.severity < 0 || d.severity > 1)
                            return Fail("Invalid damage state.", out reason);
                    if (p.mountId.Length != 0 && (!mounts.TryGetValue(p.mountId, out var md) ||
                        !md.AcceptedPartIds.Contains(p.definitionId) || !occupied.Add(p.mountId)))
                        return Fail("Invalid, incompatible or multiply occupied mount.", out reason);
                }
                foreach (var m in c.mounts)
                {
                    if (m == null || m.id == null || !mounts.TryGetValue(m.id, out var md) ||
                        !seenMounts.Add(m.id) || !ValidPoints(m.secured, md.Fasteners) ||
                        !ValidPoints(m.connected, md.Connectors) ||
                        (!occupied.Contains(m.id) && (m.secured.Count != 0 || m.connected.Count != 0)))
                        return Fail("Invalid mount service state.", out reason);
                }
                state = c;
                reason = null;
                return true;
            }
            catch (Exception e) { return Fail("Could not restore snapshot: " + e.Message, out reason); }
        }
        private static bool ValidPoints(List<string> values, IReadOnlyList<string> allowed)
            => values != null && values.All(value => allowed.Contains(value)) &&
               values.Distinct(StringComparer.Ordinal).Count() == values.Count;
    }
}
