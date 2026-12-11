using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Data-only manifest. Object names are exact and unique in schema 1.
    [Serializable] public sealed class H51ManifestPart
    { public string id; public string[] damageChannels; }
    [Serializable] public sealed class H51ManifestMesh
    { public string objectName, materialId; }
    [Serializable] public sealed class H51ManifestPoint
    { public string id, tool; public Vector3 offsetMeters, releasedOffsetMeters, clearanceOffsetMeters; }
    [Serializable] public sealed class H51ManifestMount
    {
        public string id, visualName, initialPartId;
        public string[] acceptedPartIds;
        public Vector3 removalOffsetMeters;
        public H51ManifestPoint[] fasteners, connectors;
    }

    [Serializable] public sealed class H51AircraftManifest
    {
        public int schema;
        public string units, aircraftId, sourcePrefab;
        public H51ManifestPart[] parts;
        public H51ManifestMesh[] meshes;
        public H51ManifestMount[] mounts;

        private static void Check(bool value, string message)
        { if (!value) throw new ArgumentException(message); }
        private static bool Id(string s) => !string.IsNullOrWhiteSpace(s) && s == s.Trim();
        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        private static bool Unique(IEnumerable<string> values)
        {
            var list = values.ToArray();
            return list.All(Id) && list.Distinct(StringComparer.Ordinal).Count() == list.Length;
        }
        public static H51AircraftManifest Parse(string json)
        {
            var m = JsonUtility.FromJson<H51AircraftManifest>(json);
            if (m == null) throw new ArgumentException("Manifest JSON is empty.");
            m.Validate();
            return m;
        }
        public void Validate()
        {
            Check(schema == 1 && units == "meters" && Id(aircraftId), "Unknown schema, units or aircraft ID.");
            Check(Id(sourcePrefab) && sourcePrefab.StartsWith("Assets/", StringComparison.Ordinal) &&
                sourcePrefab.EndsWith(".prefab", StringComparison.Ordinal) &&
                !sourcePrefab.Contains("..") && !sourcePrefab.Contains("\\"), "Invalid source prefab path.");
            Check(parts != null && parts.Length > 0 && parts.All(p => p != null) &&
                Unique(parts.Select(p => p.id)), "Missing or duplicate part definitions.");
            Check(meshes != null && meshes.Length > 0 && meshes.All(p => p != null) &&
                Unique(meshes.Select(p => p.objectName)) && meshes.All(p => Id(p.materialId)),
                "Invalid or duplicate mesh bindings.");
            Check(mounts != null && mounts.Length > 0 && mounts.All(m => m != null) &&
                Unique(mounts.Select(m => m.id)) && Unique(mounts.Select(m => m.visualName)),
                "Invalid or duplicate mounts/visuals.");
            foreach (var p in parts)
                Check(p.damageChannels != null && Unique(p.damageChannels), "Invalid damage channels: " + p.id);
            foreach (var m in mounts)
            {
                Check(meshes.Any(x => x.objectName == m.visualName), "Missing visual binding: " + m.visualName);
                Check(m.acceptedPartIds != null && m.acceptedPartIds.Length > 0 && Unique(m.acceptedPartIds) &&
                    m.acceptedPartIds.All(id => parts.Any(p => p.id == id)) &&
                    m.acceptedPartIds.Contains(m.initialPartId), "Invalid compatibility/initial part: " + m.id);
                Check(Finite(m.removalOffsetMeters) && m.removalOffsetMeters.sqrMagnitude > .000001f,
                    "Removal offset must be nonzero and finite: " + m.id);
                Check(m.fasteners != null && m.connectors != null &&
                    m.fasteners.Concat(m.connectors).All(p => p != null && Id(p.tool) && Finite(p.offsetMeters) && Finite(p.releasedOffsetMeters) && Finite(p.clearanceOffsetMeters)) &&
                    Unique(m.fasteners.Concat(m.connectors).Select(p => p.id)), "Invalid service points: " + m.id);
            }
        }
        public H51ComponentAssembly CreateAssembly()
        {
            Validate();
            return new H51ComponentAssembly(aircraftId,
                parts.Select(p => new H51PartDefinition(p.id, p.damageChannels)),
                mounts.Select(m => new H51MountDefinition(m.id, m.acceptedPartIds,
                    m.fasteners.Select(p => p.id).ToArray(), m.connectors.Select(p => p.id).ToArray())));
        }
    }
}
