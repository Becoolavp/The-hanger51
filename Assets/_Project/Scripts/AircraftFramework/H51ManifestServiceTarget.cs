using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Authored service targets bind to the same fixture state as editor diagnostics.
    public sealed class H51ManifestServiceTarget : MonoBehaviour
    {
        [SerializeField] private H51ManifestFixture fixture;
        [SerializeField] private int mountIndex;
        [SerializeField] private string pointId;
        private Renderer[] surfaces;
        private MaterialPropertyBlock[] originals;
        public H51ManifestFixture Fixture => fixture;
        public int MountIndex => mountIndex;
        public string PointId => pointId;
        public string Label => fixture.ActionLabel(mountIndex, pointId);
        public bool Allowed(out string reason) => fixture.CanAct(mountIndex, pointId, out reason);
        public bool Act(out string reason) => fixture.Act(mountIndex, pointId, out reason);
        public void Configure(H51ManifestFixture owner, int index, string point)
        { fixture = owner; mountIndex = index; pointId = point; }
        public void Highlight(bool on, bool allowed)
        {
            if (on)
            {
                if (originals == null)
                {
                    surfaces = GetComponentsInChildren<Renderer>();
                    originals = new MaterialPropertyBlock[surfaces.Length];
                    for (int i = 0; i < surfaces.Length; i++)
                    {
                        originals[i] = new MaterialPropertyBlock();
                        surfaces[i].GetPropertyBlock(originals[i]);
                    }
                }
                for (int i = 0; i < surfaces.Length; i++)
                {
                    if (surfaces[i] == null) continue;
                    var block = new MaterialPropertyBlock();
                    surfaces[i].GetPropertyBlock(block);
                    block.SetColor("_BaseColor", allowed ? new Color(.4f,1f,.45f) : new Color(1f,.55f,.22f));
                    surfaces[i].SetPropertyBlock(block);
                }
            }
            else if (originals != null)
            {
                for (int i = 0; i < surfaces.Length; i++)
                    if (surfaces[i] != null) surfaces[i].SetPropertyBlock(originals[i]);
                originals = null;
            }
        }
        private void OnDisable() => Highlight(false,false);
    }
}
