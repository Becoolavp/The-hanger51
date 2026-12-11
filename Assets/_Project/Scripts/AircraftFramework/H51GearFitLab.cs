using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hanger51.AircraftFramework
{
    // Game-art-only preview: an illustrative rigid fold, not real aircraft
    // actuation, operating logic, mechanical geometry or a fit certification.
    public sealed class H51GearFitLab : MonoBehaviour
    {
        [Serializable] public sealed class VisualLink
        {
            public Transform door,visual;
            public Vector3 edgeLocal,fixedAnchor;
            public void UpdatePose()
            {
                Vector3 edge=door.TransformPoint(edgeLocal);
                Vector3 delta=edge-fixedAnchor;
                visual.position=(edge+fixedAnchor)*.5f;
                if(delta.sqrMagnitude>.000001f)
                    visual.rotation=Quaternion.FromToRotation(Vector3.up,delta);
                visual.localScale=new Vector3(.07f,Mathf.Max(.006f,delta.magnitude*.5f),.07f);
            }
        }
        [Serializable] public sealed class Assembly
        {
            public string label;
            public Transform gear;
            public Vector3 foldAxis;
            public float foldAngle;
            public MeshFilter[] tires;
            public Renderer bay;
            public Transform[] doors;
            public float[] openAngles;
            public Quaternion gearDown;
            public Vector3 deployedPosition;
            [NonSerialized] public Vector3[] points;
            [NonSerialized] public Quaternion trialRotation;
            [NonSerialized] public Vector3 trialPosition;
            [NonSerialized] public Bounds trialBounds;
            [NonSerialized] public int trialOutside;
            public Quaternion[] doorClosed;
            public VisualLink[] links;
        }
        [SerializeField] private Assembly[] groups;
        [SerializeField] private MeshCollider[] shell;
        private float progress,target;
        private bool doorOnly,staticTrial;
        private int checkpoint;
        private string report="F8: detailed report in Console. F10: static fit trial.";
        private static readonly Vector3[] Axes={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
        public void Configure(Assembly[] value,MeshCollider[] skins)
        {
            groups=value;shell=skins;
            foreach(var a in groups)
            {
                a.gearDown=a.gear.rotation;
                a.deployedPosition=a.gear.position;
                a.doorClosed=a.doors.Select(t=>t.rotation).ToArray();
            }
        }
        public void ApplyDeployedForSetup()=>Pose(0,false);
        private void Awake()
        {
            if(groups==null||groups.Length!=3){enabled=false;return;}
            Pose(0,false);
            foreach(var a in groups)PrepareTrial(a);
            ReportSummary();
        }
        private void Pose(float p,bool onlyDoors)
        {
            foreach(var a in groups)
            {
                float fold=onlyDoors?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(p/.75f));
                float close=onlyDoors?Mathf.SmoothStep(0,1,p):
                    Mathf.SmoothStep(0,1,Mathf.Clamp01((p-.75f)/.25f));
                a.gear.position=a.deployedPosition;
                a.gear.rotation=Quaternion.AngleAxis(a.foldAngle*fold,a.foldAxis)*a.gearDown;
                for(int i=0;i<a.doors.Length;i++)
                    a.doors[i].rotation=a.doorClosed[i]*
                        Quaternion.AngleAxis(a.openAngles[i]*(1-close),Vector3.forward);
                if(a.links!=null)foreach(var link in a.links)link.UpdatePose();
            }
        }
        // Generic rigid game-mesh packaging test. Candidates are static
        // placements, not physically connected mechanisms or motion paths.
        // No geometry is scaled or hidden. No real-aircraft data is used.
        private void PrepareTrial(Assembly a)
        {
            var points=new List<Vector3>();
            foreach(var mf in a.gear.GetComponentsInChildren<MeshFilter>())
            {
                if(mf.sharedMesh==null||!mf.sharedMesh.isReadable)
                    throw new InvalidOperationException("Fit lab requires readable meshes: "+mf.name);
                foreach(var vertex in mf.sharedMesh.vertices)
                    points.Add(Quaternion.Inverse(a.gearDown)*
                        (mf.transform.TransformPoint(vertex)-a.deployedPosition));
            }
            if(points.Count==0)throw new InvalidOperationException("Empty visual gear: "+a.label);
            a.points=points.ToArray();
            Bounds bay=a.bay.bounds;
            // This is the measured AABB of the existing art cavity, not a
            // usable volume guarantee. Its entire contents are optimistic.
            float best=float.PositiveInfinity;
            foreach(var forward in Axes)
            foreach(var up in Axes)
            {
                if(Mathf.Abs(Vector3.Dot(forward,up))>.01f)continue;
                var q=Quaternion.LookRotation(forward,up)*a.gearDown;
                var bounds=RotatedBounds(a.points,q);
                var extra=Vector3.Max(Vector3.zero,bounds.size-bay.size);
                // Compare only static bounding-box overflow, not actual
                // mechanism kinematics, shell thickness or structural fit.
                float score=extra.sqrMagnitude;
                if(score>=best)continue;
                best=score;
                a.trialRotation=q;
                a.trialPosition=bay.center-bounds.center;
                a.trialBounds=new Bounds(bay.center,bounds.size);
            }
            a.trialOutside=Outside(a,a.trialPosition,a.trialRotation);
        }
        private static Bounds RotatedBounds(Vector3[] points,Quaternion q)
        {
            var b=new Bounds(q*points[0],Vector3.zero);
            for(int i=1;i<points.Length;i++)b.Encapsulate(q*points[i]);
            return b;
        }
        private static int Outside(Assembly a,Vector3 position,Quaternion q)
        {
            var bounds=a.bay.bounds;
            int outside=0;
            foreach(var point in a.points)
                if(!bounds.Contains(position+q*point))outside++;
            return outside;
        }
        private static string Dim(Vector3 p)=>p.x.ToString("F2")+"/"+p.y.ToString("F2")+"/"+p.z.ToString("F2");
        private void ReportSummary()
        {
            var sb=new StringBuilder();
            foreach(var a in groups)
            {
                Vector3 extra=Vector3.Max(Vector3.zero,a.trialBounds.size-a.bay.bounds.size);
                sb.Append(a.label).Append(": ").Append(a.trialOutside>0?"NO AABB FIT":"AABB ONLY")
                    .Append(" | excess X/Y/Z ").Append(Dim(extra)).Append('\n');
            }
            report=sb.ToString();
        }
        private void ShowTrial()
        {
            staticTrial=true;doorOnly=false;progress=0;target=0;
            Pose(0,false); // Doors stay open for inspection.
            foreach(var a in groups)
            {
                a.gear.SetPositionAndRotation(a.trialPosition,a.trialRotation);
            }
            Physics.SyncTransforms();
        }
        private void ResetPreview()
        {
            staticTrial=false;doorOnly=false;progress=0;target=0;checkpoint=0;
            Pose(0,false);
            Physics.SyncTransforms();
        }
        private void Update()
        {
            var k=Keyboard.current;
            if(k==null||Cursor.lockState!=CursorLockMode.Locked)return;
            if(k.f10Key.wasPressedThisFrame)
            {
                if(staticTrial)ResetPreview();else ShowTrial();
            }
            if(k.f7Key.wasPressedThisFrame)
            {
                if(staticTrial||doorOnly){ResetPreview();target=1;}
                else target=target>.5f?0:1;
            }
            if(k.f9Key.wasPressedThisFrame)
            {
                if(staticTrial||!doorOnly)
                {ResetPreview();doorOnly=true;target=1;}
                else target=target>.5f?0:1;
            }
            if(k.f11Key.wasPressedThisFrame)
            {
                if(staticTrial||doorOnly)ResetPreview();
                checkpoint=(checkpoint+1)%3;
                progress=target=checkpoint==0?0:checkpoint==1?.375f:1;
                Pose(progress,false);
                Physics.SyncTransforms();
            }
            if(k.f8Key.wasPressedThisFrame)Audit();
            if(staticTrial)return;
            float next=Mathf.MoveTowards(progress,target,Time.deltaTime/4f);
            if(!Mathf.Approximately(next,progress)){progress=next;Pose(progress,doorOnly);}
        }
        private void Audit()
        {
            // Restore the deployed transforms temporarily so the baseline
            // sampling is independent of whichever view the player selected.
            bool wasTrial=staticTrial;
            float oldProgress=progress,oldTarget=target;
            bool oldDoorOnly=doorOnly;
            int oldCheckpoint=checkpoint;
            Pose(0,false);
            Physics.SyncTransforms();
            var sb=new StringBuilder("C5A STATIC GAME-MESH FIT LAB (not clearance proof)\n");
            sb.AppendLine("Full assembly vertex envelope, world X/Y/Z. Counts include duplicated imported vertices.");
            sb.AppendLine("Trial = best of 24 axis-aligned rigid placements; doors open. No scaling or functional linkage.");
            try
            {
                foreach(var a in groups)
                {
                    var final=Quaternion.AngleAxis(a.foldAngle,a.foldAxis)*a.gearDown;
                    int baselineOutside=Outside(a,a.deployedPosition,final);
                    Vector3 deficit=Vector3.Max(Vector3.zero,a.trialBounds.size-a.bay.bounds.size);
                    int[] crossings=new int[3];
                    int samples=0;
                    foreach(var tire in a.tires)
                    {
                        var vertices=tire.sharedMesh.vertices;
                        int stride=Mathf.Max(1,vertices.Length/96);
                        for(int i=0;i<vertices.Length;i+=stride)
                        {
                            var local=Quaternion.Inverse(a.gearDown)*
                                (tire.transform.TransformPoint(vertices[i])-a.deployedPosition);
                            Vector3 last=a.deployedPosition+a.gearDown*local;
                            samples++;
                            for(int step=1;step<=24;step++)
                            {
                                Vector3 next=a.deployedPosition+
                                    (Quaternion.AngleAxis(a.foldAngle*step/24f,a.foldAxis)*a.gearDown)*local;
                                Vector3 delta=next-last;float length=delta.magnitude;
                                if(length>.0001f)
                                    foreach(var skin in shell)
                                    {
                                        RaycastHit hit;
                                        if(skin.Raycast(new Ray(last,delta/length),out hit,length)||
                                           skin.Raycast(new Ray(next,-delta/length),out hit,length))
                                        {crossings[(step-1)/8]++;break;}
                                    }
                                last=next;
                            }
                        }
                    }
                    sb.Append(a.label).Append(": ").Append(a.trialOutside>0?"NO AABB FIT":"AABB ONLY - NOT A PASS")
                        .Append(" | bay size ").Append(Dim(a.bay.bounds.size))
                        .Append(" | trial size ").Append(Dim(a.trialBounds.size))
                        .Append(" | excess ").Append(Dim(deficit))
                        .Append(" | all-mesh verts outside: baseline ").Append(baselineOutside)
                        .Append(", trial ").Append(a.trialOutside).Append('/').Append(a.points.Length)
                        .Append(" | baseline tire sweep samples ").Append(samples)
                        .Append(" | crossings early/mid/late ").Append(crossings[0]).Append('/')
                        .Append(crossings[1]).Append('/').Append(crossings[2]).AppendLine();
                }
                sb.AppendLine("Not tested: arbitrary rotations, exact cavity occupancy, component/door intersections, linkage or a new path.");
                Debug.Log(sb.ToString());
                ReportSummary();
            }
            finally
            {
                if(wasTrial)ShowTrial();
                else{staticTrial=false;doorOnly=oldDoorOnly;Pose(oldProgress,oldDoorOnly);}
                progress=oldProgress;target=oldTarget;checkpoint=oldCheckpoint;
                Physics.SyncTransforms();
            }
        }
        private void OnGUI()
        {
            float width=Mathf.Min(660,Screen.width-24);
            GUI.Box(new Rect(12,135,width,170),"");
            GUI.Label(new Rect(22,140,width-20,24),"F7: C4 baseline | F8: detailed Console report | F9: doors");
            GUI.Label(new Rect(22,165,width-20,24),"F10: static fit trial / reset | F11: baseline checkpoints");
            GUI.Label(new Rect(22,190,width-20,24),staticTrial?
                "STATIC TRIAL — disconnected placement, doors open":
                (doorOnly?"Door-only baseline":"C4 motion baseline")+" | "+Mathf.RoundToInt(progress*100)+"%");
            GUI.Label(new Rect(22,215,width-20,90),report);
        }
    }
}
