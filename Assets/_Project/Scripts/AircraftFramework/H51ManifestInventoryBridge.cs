using System;
using System.Collections.Generic;
using Hanger51.Inventory;
using Hanger51.Player;
using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Scoped adapter for the single original test part. Actual inventory slots hold one
    // non-stackable instance token. The assembly remains the sole condition authority.
    // No global ownership transfer, replacement parts or save migration yet.
    [DefaultExecutionOrder(200)]
    public sealed class H51ManifestInventoryBridge : MonoBehaviour
    {
        public const string MountTarget = "__fixture_install_target";
        [SerializeField] private H51ManifestFixture fixture;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private InventoryItemDropper dropper;
        [SerializeField] private Transform wrenchView;
        private InventoryItemDefinition partItem, wrench;
        private bool externalPose, authorizeInstall, pendingAutoStore;
        private string transferMessage="";
        private float transferMessageUntil;
        private Collider[] capColliders;
        private Vector3 capSize;
        private readonly Dictionary<H51ManifestPointBinding,GameObject> boltSeats =
            new Dictionary<H51ManifestPointBinding,GameObject>();
        private Material seatMaterial;
        private Transform Cap => fixture.Bindings[0].visual;
        private bool HasPart => partItem != null && inventory.CountItem(partItem) == 1;
        private bool Carrying => HasPart && inventory.EquippedItem == partItem;
        private bool WrenchEquipped => wrench != null && inventory.EquippedItem == wrench;
        public string Hud => !fixture.Ready ? "Fixture unavailable" :
            "Load output " + fixture.DemoOutput(0).ToString("F0") + "% | Equipped: " +
            (inventory.EquippedItem == null ? "None" : inventory.EquippedItem.DisplayName) +
            (fixture.Installed(0) ? " | Bolts released: " : " | Bolts stored: ") + ReleasedBoltCount() +
            (pendingAutoStore ? " | Removing cap..." :
                Time.unscaledTime<transferMessageUntil ? " | "+transferMessage : "");
        private int ReleasedBoltCount()
        {
            if (!fixture.Ready) return 0;
            int count=0;
            foreach(var p in fixture.Bindings[0].points)
                if(fixture.IsFastener(0,p.id) && !fixture.PointAttached(0,p.id) &&
                    fixture.PointMotionComplete(0,p)) count++;
            return count;
        }
        public string TargetStatus(H51ManifestServiceTarget target)
        {
            if(!fixture.Ready)return "Fixture unavailable";
            if(fixture.IsFastener(0,target.PointId))
                return !fixture.PointMotionComplete(0,FindPoint(target.PointId)) ? "Bolt: moving" :
                    fixture.PointAttached(0,target.PointId) ? "Bolt: installed" :
                    fixture.Installed(0) ? "Bolt: released, ready to reinstall" : "Bolt: stored";
            if(!string.IsNullOrEmpty(target.PointId) && target.PointId!=MountTarget)
                return fixture.PointAttached(0,target.PointId) ? "Connector: attached" : "Connector: disconnected";
            var p=fixture.ReadOriginalPart(0);
            return "Cap — "+p.health.ToString("F0")+"% | "+p.hours.ToString("F1")+" h | "+
                string.Join(", ",p.damage.ConvertAll(x=>x.id+" "+(x.severity*100).ToString("F0")+"%"))+
                " | ID "+p.serial.Substring(0,8);
        }
        private H51ManifestPointBinding FindPoint(string id) =>
            Array.Find(fixture.Bindings[0].points,p=>p.id==id);
        public void Configure(H51ManifestFixture f,PlayerInventory inv,FirstPersonController controller,
            InventoryItemDropper itemDropper,Transform toolView)
        { fixture=f; inventory=inv; player=controller; dropper=itemDropper; wrenchView=toolView; }

        private void Start()
        {
            if (fixture == null || !fixture.Ready || fixture.Bindings.Length != 1 ||
                inventory == null || player == null || dropper == null)
            { Debug.LogError("H51 Step 192: invalid single-fixture setup."); enabled=false; return; }
            capColliders=Cap.GetComponentsInChildren<Collider>(true);
            var renderers=Cap.GetComponentsInChildren<Renderer>();
            if(renderers.Length>0)
            {
                var bounds=renderers[0].bounds;
                foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                capSize=bounds.size;
            }
            else capSize=new Vector3(.46f,.06f,.46f);
            var state=fixture.ReadOriginalPart(0);
            partItem=ScriptableObject.CreateInstance<InventoryItemDefinition>();
            partItem.name="ManifestModuleInstance";
            RefreshItem(state);
            wrench=ScriptableObject.CreateInstance<InventoryItemDefinition>();
            wrench.name="ManifestDemoWrench";
            wrench.Configure("h51.fixture.wrench","Demo wrench","Required for the two retainers.",1,
                Color.gray,true,null,Vector3.one);
            if(inventory.AddItem(wrench,1)!=0)
                Debug.LogError("H51 Step 192: no room for the test wrench.");
            fixture.ExternalPose = i => i==0 && externalPose;
            fixture.ExternalInstallAllowed = i => i!=0 || authorizeInstall;
            dropper.OverrideDrop=Drop;
            CreateBoltSeats();
        }
        // Permanent cap geometry, independent of attachment state. The dark discs
        // approximate holes in this fixture only; future meshes should model real bores.
        // Their separate triggers are enabled only when a seated cap has a loose bolt.
        private void CreateBoltSeats()
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)shader=Shader.Find("Standard");
            if(shader!=null)
            {
                seatMaterial=new Material(shader){name="H51 empty bolt seat (test)"};
                seatMaterial.color=new Color(.045f,.055f,.06f,1);
            }
            foreach(var p in fixture.Bindings[0].points)
            {
                if(!fixture.IsFastener(0,p.id))continue;
                var seat=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                seat.name="Permanent bolt seat "+p.id;
                seat.transform.SetPositionAndRotation(p.marker.position-p.marker.up*.013f,p.marker.rotation);
                seat.transform.localScale=new Vector3(.062f,.004f,.062f);
                // Follow the cap through lift, carry, inventory and drop. The seat
                // remains under the bolt head even when the bolt is installed.
                seat.transform.SetParent(Cap,true);
                var renderer=seat.GetComponent<Renderer>();
                if(seatMaterial!=null)renderer.sharedMaterial=seatMaterial;
                var solid=seat.GetComponent<Collider>();
                if(solid!=null)solid.enabled=false;
                // A shallow trigger slightly above the seat makes it easy to target
                // from an oblique first-person angle without creating solid geometry.
                var hit=seat.AddComponent<BoxCollider>();
                hit.isTrigger=true; hit.center=new Vector3(0,3f,0);
                hit.size=new Vector3(1.2f,8f,1.2f);
                var target=seat.AddComponent<H51ManifestServiceTarget>();
                target.Configure(fixture,0,p.id);
                hit.enabled=false;
                boltSeats.Add(p,seat);
            }
        }
        private void UpdateBoltPresentation()
        {
            bool installed=fixture.Installed(0);
            var pose=fixture.Bindings[0].installedPose;
            bool capSeated=installed && Vector3.Distance(Cap.position,pose.position)<=.005f &&
                Quaternion.Angle(Cap.rotation,pose.rotation)<=1f;
            foreach(var entry in boltSeats)
            {
                var p=entry.Key;
                bool attached=fixture.PointAttached(0,p.id);
                bool settled=fixture.PointMotionComplete(0,p);
                // Released hardware remains staged in the air while the cap is
                // seated. As soon as removal begins it is stored out of sight.
                // It returns only after the cap finishes the installation motion.
                // State and the actual hardware object are never recreated.
                bool showHardware=capSeated;
                if(p.hardware.gameObject.activeSelf!=showHardware)
                    p.hardware.gameObject.SetActive(showHardware);
                // The seat mesh is permanent and follows the cap. Only its
                // interaction hitbox changes, so a carried/loose cap cannot be
                // accidentally targeted as an installable bolt location.
                var hit=entry.Value.GetComponent<BoxCollider>();
                bool canTarget=capSeated && !attached && settled;
                if(hit.enabled!=canTarget)hit.enabled=canTarget;
            }
        }
        private void RefreshItem(H51PartState state)
        {
            // Never infer legacy Merlin condition from item names. Unique runtime item
            // points at the assembly's original serial and cannot be stacked.
            string details="Serial "+state.serial+"\n"+state.health.ToString("F1")+"% | "+
                state.hours.ToString("F1")+" h\n"+
                string.Join(", ",state.damage.ConvertAll(d=>d.id+" "+(d.severity*100).ToString("F0")+"%"));
            partItem.Configure("h51.fixture.instance."+state.serial,"Test cap "+state.health.ToString("F0")+"%",
                details,1,new Color(.36f,.46f,.22f),true,null,Vector3.one);
        }
        private void SetColliders(bool enabledValue)
        { foreach(var c in capColliders) if(c!=null)c.enabled=enabledValue; }
        private void LateUpdate()
        {
            if(partItem==null || !fixture.Ready)return;
            if(wrenchView!=null)wrenchView.gameObject.SetActive(WrenchEquipped);
            UpdateBoltPresentation();
            if(pendingAutoStore && !fixture.Busy(0) &&
                Quaternion.Angle(Cap.rotation,fixture.Bindings[0].removedPose.rotation)<=1f)
            {
                pendingAutoStore=false;
                bool stored=StoreOriginal(false,out var reason);
                transferMessage=stored ? "Cap stored in inventory (I)" : reason;
                transferMessageUntil=Time.unscaledTime+4f;
            }
            if(!externalPose)return;
            if(HasPart)
            {
                Cap.gameObject.SetActive(Carrying);
                SetColliders(false);
                if(Carrying)
                {
                    var cam=player.PlayerCamera.transform;
                    Cap.SetPositionAndRotation(cam.TransformPoint(new Vector3(.43f,-.35f,.86f)),
                        cam.rotation*Quaternion.Euler(-90,0,0));
                }
            }
        }
        public string Label(H51ManifestServiceTarget t)
        {
            if(t.PointId==MountTarget)return "Install carried cap";
            if(fixture.IsFastener(0,t.PointId))
                return (fixture.PointAttached(0,t.PointId) ? "Remove bolt " : "Install bolt ") + t.PointId;
            if(string.IsNullOrEmpty(t.PointId))return fixture.Installed(0) ?
                "Remove cap to inventory" : "Pick up cap to inventory";
            return t.Label;
        }
        private static bool Deny(string why,out string reason){reason=why;return false;}
        public bool CanAct(H51ManifestServiceTarget t,out string reason)
        {
            reason=null;
            if(!enabled || partItem==null || t.MountIndex!=0)return Deny("Fixture not ready.",out reason);
            if(pendingAutoStore)return Deny("Wait for removal to finish.",out reason);
            if(string.IsNullOrEmpty(t.PointId) && fixture.Installed(0))
            {
                if(!t.Allowed(out reason))return false;
                if(inventory.CountItem(partItem)!=0)return Deny("Part ownership invalid.",out reason);
                if(!HasFreeSlot())return Deny("Inventory full; free a slot before removal.",out reason);
                return true;
            }
            if(t.PointId==MountTarget)
            {
                if(fixture.Installed(0))return Deny("Mount is occupied.",out reason);
                if(!Carrying)return Deny("Equip the original cap in inventory (I).",out reason);
                if(fixture.Busy(0))return Deny("Wait for the animation.",out reason);
                return true;
            }
            if(string.IsNullOrEmpty(t.PointId) && !fixture.Installed(0))
            {
                if(HasPart)return Deny("Already in inventory.",out reason);
                if(fixture.Busy(0))return Deny("Wait for removal to finish.",out reason);
                return true;
            }
            if(fixture.IsFastener(0,t.PointId) &&
                (!fixture.Installed(0) || Vector3.Distance(Cap.position,fixture.Bindings[0].installedPose.position)>.005f ||
                 Quaternion.Angle(Cap.rotation,fixture.Bindings[0].installedPose.rotation)>1f))
                return Deny("Seat the cap before servicing the bolts.",out reason);
            if(fixture.ToolFor(0,t.PointId)=="demo wrench" && !WrenchEquipped)
                return Deny("Equip the demo wrench (I).",out reason);
            return t.Allowed(out reason);
        }
        public bool Act(H51ManifestServiceTarget t,out string reason)
        {
            if(!CanAct(t,out reason))return false;
            if(t.PointId==MountTarget)return Install(out reason);
            if(string.IsNullOrEmpty(t.PointId))
            {
                if(!fixture.Installed(0))return StoreOriginal(true,out reason);
                if(!t.Act(out reason))return false;
                pendingAutoStore=true;
                return true;
            }
            return t.Act(out reason);
        }
        private int FindPartSlot()
        {
            for(int i=0;i<inventory.SlotCount;i++)
                if(inventory.GetSlot(i).Item==partItem)return i;
            return -1;
        }
        private bool HasFreeSlot()
        {
            for(int i=0;i<inventory.SlotCount;i++)
                if(inventory.GetSlot(i).IsEmpty)return true;
            return false;
        }
        private bool StoreOriginal(bool autoEquip,out string reason)
        {
            reason=null;
            var original=fixture.ReadOriginalPart(0);
            if(original==null || original.mountId!="" || inventory.CountItem(partItem)!=0)
                return Deny("Part ownership invalid.",out reason);
            RefreshItem(original);
            if(inventory.AddItem(partItem,1)!=0)return Deny("Inventory full; part stays where it is.",out reason);
            externalPose=true;
            SetColliders(false);
            int slot=FindPartSlot();
            if(autoEquip && slot>=0 && inventory.EquippedItem!=partItem)inventory.ToggleEquipSlot(slot);
            // Automatic removal stows the original cap; the player explicitly equips it via I.
            if(!autoEquip)Cap.gameObject.SetActive(false);
            return true;
        }
        private bool Install(out string reason)
        {
            reason=null;
            if(!Carrying || fixture.Installed(0))return Deny("Equip the compatible cap first.",out reason);
            // Consume the one inventory token first; restore it on a failed state action.
            if(!inventory.TryRemoveFirstItem(partItem,out _))return Deny("Part not in inventory.",out reason);
            bool success;
            authorizeInstall=true;
            try{success=fixture.Act(0,null,out reason);}
            finally{authorizeInstall=false;}
            if(!success)
            {
                if(inventory.AddItem(partItem,1)==0)
                { int slot=FindPartSlot(); if(slot>=0)inventory.ToggleEquipSlot(slot); }
                else Debug.LogError("H51 Step 192: failed to restore inventory token.");
                return false;
            }
            externalPose=false;
            Cap.gameObject.SetActive(true);
            SetColliders(true);
            return true;
        }
        private bool Drop(int slot,out string reason)
        {
            var selected=inventory.GetSlot(slot);
            if(selected==null || selected.IsEmpty)return Deny("Select a part.",out reason);
            if(selected.Item!=partItem)return Deny("The test wrench stays in inventory for this fixture.",out reason);
            if(!HasPart || fixture.Installed(0))return Deny("Invalid part ownership.",out reason);
            var cam=player.PlayerCamera.transform;
            var forward=Vector3.ProjectOnPlane(cam.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=transform.forward;
            var candidate=transform.position+forward*1.15f;
            var hits=Physics.RaycastAll(candidate+Vector3.up*1.8f,Vector3.down,4f,~0,
                QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            RaycastHit support=default;
            foreach(var hit in hits)
            {
                if(hit.collider.transform.IsChildOf(transform) || hit.collider.transform==transform ||
                    hit.collider.GetComponentInParent<H51ManifestFixture>()!=null || hit.normal.y<.65f)continue;
                support=hit;break;
            }
            if(support.collider==null)return Deny("No clear surface to place part.",out reason);
            var half=Vector3.Max(capSize*.5f,Vector3.one*.01f);
            var placeCenter=support.point+Vector3.up*(half.y+.025f);
            foreach(var overlap in Physics.OverlapBox(placeCenter,half,Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
            {
                if(overlap==support.collider || overlap.transform==Cap || overlap.transform.IsChildOf(Cap))continue;
                return Deny("Placement obstructed. Face a clear floor or bench area.",out reason);
            }
            if(!inventory.TryRemoveFirstItem(partItem,out _))return Deny("Could not remove inventory token.",out reason);
            externalPose=true;
            Cap.gameObject.SetActive(true);
            Cap.SetPositionAndRotation(support.point,fixture.Bindings[0].installedPose.rotation);
            var rs=Cap.GetComponentsInChildren<Renderer>();
            if(rs.Length>0)
            {
                Bounds b=rs[0].bounds;
                foreach(var r in rs)b.Encapsulate(r.bounds);
                Cap.position+=Vector3.up*(support.point.y-b.min.y+.02f);
            }
            SetColliders(true);
            reason="Placed original cap — "+fixture.ReadOriginalPart(0).health.ToString("F0")+"%.";
            return true;
        }
        private void OnDestroy()
        {
            if(dropper!=null)dropper.OverrideDrop=null;
            if(fixture!=null){fixture.ExternalPose=null;fixture.ExternalInstallAllowed=null;}
            foreach(var entry in boltSeats)
            {
                if(entry.Key.hardware!=null)entry.Key.hardware.gameObject.SetActive(true);
                if(entry.Value!=null)Destroy(entry.Value);
            }
            if(seatMaterial!=null)Destroy(seatMaterial);
            if(partItem!=null)Destroy(partItem);
            if(wrench!=null)Destroy(wrench);
        }
    }
}
