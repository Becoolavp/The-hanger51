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
    public sealed class H51GearVisualPosePreview : MonoBehaviour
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
                visual.localScale=new Vector3(.035f,Mathf.Max(.004f,delta.magnitude*.5f),.035f);
                // Cosmetic strap has no span at the exact closed pose.
                visual.GetComponent<Renderer>().enabled=delta.sqrMagnitude>.000064f;
            }
        }
        [Serializable] public sealed class Assembly
        {
            public string label;
            public Transform gear;
            public Vector3 foldAxis,alternativeAxis;
            public float foldAngle;
            public MeshFilter[] tires;
            public Renderer bay;
            public MeshCollider bayCollider;
            public MeshCollider[] doorColliders;
            public Transform[] doors;
            public float[] openAngles;
            public Quaternion gearDown;
            public Vector3 deployedPosition;
            [NonSerialized] public Vector3[] points;
            [NonSerialized] public Quaternion trialRotation;
            [NonSerialized] public Vector3 trialPosition;
            [NonSerialized] public Bounds trialBounds;
            [NonSerialized] public int trialOutside;
            [NonSerialized] public Vector3 artPosition;
            [NonSerialized] public Quaternion artRotation;
            [NonSerialized] public float baseScore,artScore;
            public Quaternion[] doorClosed;
            public VisualLink[] links;
        }
        [SerializeField] private Assembly[] groups;
        [SerializeField] private MeshCollider[] shell;
        private float progress,target;
        private bool doorOnly,staticTrial,trialDoorsClosed;
        private bool alternative=true;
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
            // Sample closed visual art without modifying any mesh.
            Pose(1,true);
            Physics.SyncTransforms();
            bool backfaces=Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces=true;
                foreach(var a in groups)PrepareArtPose(a);
            }
            finally
            {
                Physics.queriesHitBackfaces=backfaces;
                Pose(0,false);
                Physics.SyncTransforms();
            }
            ReportSummary();
        }
        private string DirectionLabel=>alternative?"Surface-ranked visual pose":"C5B5 rigid fold baseline";
        private Quaternion BaselineEnd(Assembly a)=>Quaternion.AngleAxis(a.foldAngle,a.alternativeAxis)*a.gearDown;
        private void VisualPose(Assembly a,float fold,out Vector3 position,out Quaternion rotation)
        {
            // A generic artistic interpolation between displayed poses.
            // Not a physical mechanism or a validated collision-free path.
            if(alternative && a.artScore<a.baseScore)
            {
                position=Vector3.Lerp(a.deployedPosition,a.artPosition,fold);
                rotation=Quaternion.Slerp(a.gearDown,a.artRotation,fold);
            }
            else
            {
                position=a.deployedPosition;
                rotation=Quaternion.AngleAxis(a.foldAngle*fold,a.alternativeAxis)*a.gearDown;
            }
        }
        private float DoorAngle(Assembly a,int i)=>alternative&&a.label!="N"?
            Mathf.Sign(a.openAngles[i])*105f:a.openAngles[i];
        private void Pose(float p,bool onlyDoors)
        {
            foreach(var a in groups)
            {
                float fold=onlyDoors?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(p/.75f));
                float close=onlyDoors?Mathf.SmoothStep(0,1,p):
                    Mathf.SmoothStep(0,1,Mathf.Clamp01((p-.75f)/.25f));
                VisualPose(a,fold,out var position,out var rotation);
                a.gear.SetPositionAndRotation(position,rotation);
                for(int i=0;i<a.doors.Length;i++)
                    a.doors[i].rotation=a.doorClosed[i]*
                        Quaternion.AngleAxis(DoorAngle(a,i)*(1-close),Vector3.forward);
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
                // Prefer more margin if multiple candidates fit the AABB.
                float margin=Mathf.Min(bay.size.x-bounds.size.x,
                    Mathf.Min(bay.size.y-bounds.size.y,bay.size.z-bounds.size.z));
                float score=extra.sqrMagnitude+Mathf.Max(0,-margin)*.0001f-
                    Mathf.Max(0,margin)*.0001f;
                if(score>=best)continue;
                best=score;
                a.trialRotation=q;
                a.trialPosition=bay.center-bounds.center;
                a.trialBounds=new Bounds(bay.center,bounds.size);
            }
            a.trialOutside=Outside(a,a.trialPosition,a.trialRotation);
        }
        // Generic visual scene packing: cache sampled vertical columns
        // from the existing art. It is not mechanical or structural analysis.
        private struct ArtColumn
        {
            public bool valid;
            public float floor,roof;
        }
        private ArtColumn ReadArtColumn(Assembly a,float x,float z)
        {
            Bounds b=a.bay.bounds;
            float top=b.max.y+5f,bottom=b.min.y-5f,range=top-bottom;
            var down=new Ray(new Vector3(x,top,z),Vector3.down);
            var up=new Ray(new Vector3(x,bottom,z),Vector3.up);
            if(!a.bayCollider.Raycast(down,out var roof,range))return default;
            float floor=float.PositiveInfinity;
            foreach(var door in a.doorColliders)
                if(door.Raycast(up,out var hit,range))floor=Mathf.Min(floor,hit.point.y);
            if(float.IsInfinity(floor))return default;
            float ceiling=roof.point.y;
            float exterior=float.NegativeInfinity;
            foreach(var skin in shell)
                if(skin.Raycast(down,out var hit,range))exterior=Mathf.Max(exterior,hit.point.y);
            if(!float.IsNegativeInfinity(exterior))ceiling=Mathf.Min(ceiling,exterior);
            return new ArtColumn{valid=ceiling>floor,floor=floor,roof=ceiling};
        }
        private void PrepareArtPose(Assembly a)
        {
            Bounds b=a.bay.bounds;
            const float cell=.08f;
            int nx=Mathf.Max(2,Mathf.CeilToInt(b.size.x/cell)+1);
            int nz=Mathf.Max(2,Mathf.CeilToInt(b.size.z/cell)+1);
            var grid=new ArtColumn[nx,nz];
            for(int x=0;x<nx;x++)
            for(int z=0;z<nz;z++)
                grid[x,z]=ReadArtColumn(a,b.min.x+x*cell,b.min.z+z*cell);
            int stride=Mathf.Max(1,a.points.Length/400);
            float Score(Vector3 position,Quaternion rotation,bool exact)
            {
                float score=0;
                for(int i=0;i<a.points.Length;i+=stride)
                {
                    Vector3 p=position+rotation*a.points[i];
                    int ix=Mathf.RoundToInt((p.x-b.min.x)/cell),iz=Mathf.RoundToInt((p.z-b.min.z)/cell);
                    if(ix<0||ix>=nx||iz<0||iz>=nz){score+=4;continue;}
                    ArtColumn c=exact?ReadArtColumn(a,p.x,p.z):grid[ix,iz];
                    if(!c.valid){score+=4;continue;}
                    float error=Mathf.Max(0,c.floor+.012f-p.y)+Mathf.Max(0,p.y-c.roof+.012f);
                    if(error>0)score+=1+error*5;
                }
                return score;
            }
            a.artPosition=a.deployedPosition;
            a.artRotation=BaselineEnd(a);
            a.baseScore=a.artScore=Score(a.artPosition,a.artRotation,true);
            var options=new List<(float score,Vector3 p,Quaternion q)>();
            // Candidate orientations are the existing artistic fold and the
            // already available disconnected static art comparison.
            foreach(var q in new[]{BaselineEnd(a),a.trialRotation})
            {
                var bounds=RotatedBounds(a.points,q);
                Vector3 free=Vector3.Max(Vector3.zero,b.size-bounds.size)*.5f;
                Vector3 center=b.center-bounds.center;
                for(int x=-2;x<=2;x++)
                for(int y=-2;y<=2;y++)
                for(int z=-2;z<=2;z++)
                {
                    Vector3 p=center+Vector3.Scale(free,new Vector3(x,y,z)*.5f);
                    options.Add((Score(p,q,false),p,q));
                }
            }
            // Recheck a small shortlist against actual collider surfaces.
            // A lower score is only an artistic sample improvement.
            foreach(var option in options.OrderBy(o=>o.score).Take(12))
            {
                float score=Score(option.p,option.q,true);
                if(score>=a.artScore)continue;
                a.artScore=score;a.artPosition=option.p;a.artRotation=option.q;
            }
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
                sb.Append(a.label).Append(": visual score ").Append(a.baseScore.ToString("F0"))
                    .Append(" -> ").Append(a.artScore.ToString("F0"))
                    .Append(" | ").Append(a.artScore<a.baseScore?"candidate":"baseline retained").Append('\n');
            }
            report=sb.ToString();
        }
        private void ShowTrial()
        {
            staticTrial=true;doorOnly=false;progress=0;target=0;
            Pose(trialDoorsClosed?1:0,true); // Static display only; no connected mechanism.
            foreach(var a in groups)
            {
                a.gear.SetPositionAndRotation(a.trialPosition,a.trialRotation);
            }
            Physics.SyncTransforms();
        }
        private void ResetPreview()
        {
            staticTrial=false;doorOnly=false;trialDoorsClosed=false;progress=0;target=0;checkpoint=0;
            Pose(0,false);
            Physics.SyncTransforms();
        }
        private void Update()
        {
            var k=Keyboard.current;
            if(k==null||Cursor.lockState!=CursorLockMode.Locked)return;
            if(k.f5Key.wasPressedThisFrame)
            {
                ResetPreview();
                alternative=!alternative;
                ReportSummary();
            }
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
            if(k.f12Key.wasPressedThisFrame && staticTrial)
            {
                trialDoorsClosed=!trialDoorsClosed;
                ShowTrial();
            }
            if(k.f8Key.wasPressedThisFrame)Audit();
            if(staticTrial)return;
            float next=Mathf.MoveTowards(progress,target,Time.deltaTime/4f);
            if(!Mathf.Approximately(next,progress)){progress=next;Pose(progress,doorOnly);}
        }
        // Vertical game-art surface probes. Compare candidate points against
        // the actual imported cavity roof and the exact closed door skin.
        // This is deliberately not a swept-volume or engineering fit test.
        private void SurfaceAudit(Assembly a,StringBuilder sb,Vector3 position,Quaternion rotation,string poseLabel)
        {
            int tested=0,missing=0,above=0,below=0,outerAbove=0;
            var extent=a.bay.bounds;
            float top=extent.max.y+5f,bottom=extent.min.y-5f,range=top-bottom;
            int stride=Mathf.Max(1,a.points.Length/320);
            for(int i=0;i<a.points.Length;i+=stride)
            {
                var pt=position+rotation*a.points[i];
                var down=new Ray(new Vector3(pt.x,top,pt.z),Vector3.down);
                var up=new Ray(new Vector3(pt.x,bottom,pt.z),Vector3.up);
                tested++;
                RaycastHit roof;
                bool hasRoof=a.bayCollider.Raycast(down,out roof,range);
                float floor=float.PositiveInfinity;
                foreach(var door in a.doorColliders)
                {
                    RaycastHit hit;
                    if(door.Raycast(up,out hit,range))floor=Mathf.Min(floor,hit.point.y);
                }
                if(!hasRoof||float.IsInfinity(floor)){missing++;}
                else
                {
                    if(pt.y>roof.point.y+.012f)above++;
                    if(pt.y<floor-.012f)below++;
                }
                float exterior=float.NegativeInfinity;
                foreach(var skin in shell)
                {
                    RaycastHit hit;
                    if(skin.Raycast(down,out hit,range))exterior=Mathf.Max(exterior,hit.point.y);
                }
                if(!float.IsNegativeInfinity(exterior)&&pt.y>exterior+.012f)outerAbove++;
            }
            sb.Append(a.label).Append(" ").Append(poseLabel).Append(": ").Append(tested)
                .Append(" samples | missing roof/door column ").Append(missing)
                .Append(" | above roof ").Append(above).Append(" | below closed door ").Append(below)
                .Append(" | above exterior ").Append(outerAbove).AppendLine();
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
            var sb=new StringBuilder("C5B6 GAME-MESH ART POSE COMPARISON (not clearance proof)\n");
            sb.AppendLine("Active visual sweep: "+DirectionLabel);
            sb.AppendLine("Full assembly vertex envelope, world X/Y/Z. Counts include duplicated imported vertices.");
            sb.AppendLine("Trial = best of 24 axis-aligned rigid placements; doors open. No scaling or functional linkage.");
            try
            {
                foreach(var a in groups)
                {
                    VisualPose(a,1,out var endpoint,out var final);
                    int sweepOutside=Outside(a,endpoint,final);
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
                                VisualPose(a,step/24f,out var pointPosition,out var pointRotation);
                                Vector3 next=pointPosition+pointRotation*local;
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
                        .Append(" | all-mesh verts outside: selected sweep end ").Append(sweepOutside)
                        .Append(", trial ").Append(a.trialOutside).Append('/').Append(a.points.Length)
                        .Append(" | selected tire sweep samples ").Append(samples)
                        .Append(" | crossings early/mid/late ").Append(crossings[0]).Append('/')
                        .Append(crossings[1]).Append('/').Append(crossings[2]).AppendLine();
                }
                Pose(1,true);
                Physics.SyncTransforms();
                bool backfaces=Physics.queriesHitBackfaces;
                try
                {
                    Physics.queriesHitBackfaces=true;
                    foreach(var a in groups)
                    {
                        SurfaceAudit(a,sb,a.trialPosition,a.trialRotation,"static surface trial");
                        SurfaceAudit(a,sb,a.deployedPosition,BaselineEnd(a),"C5B5 baseline endpoint");
                        VisualPose(a,1,out var endpoint,out var final);
                        SurfaceAudit(a,sb,endpoint,final,"selected animated endpoint");
                        sb.AppendLine(a.label+" art score (lower better) "+a.baseScore.ToString("F2")+" -> "+a.artScore.ToString("F2"));
                    }
                }
                finally{Physics.queriesHitBackfaces=backfaces;}
                DoorSampleAudit(sb);
                sb.AppendLine("Surface probes distinguish the disconnected static trial from the selected animated endpoint. Neither is complete occupancy or swept clearance proof. No functional linkage.");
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
        private void DoorSampleAudit(StringBuilder sb)
        {
            // Sample radial segments inside visible tire art against each
            // current door collider at a few animation checkpoints.
            // Hits indicate overlap candidates; zero is not proof of no overlap.
            bool backfaces=Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces=true;
                foreach(float p in new[]{0f,.25f,.5f,.75f,.875f,1f})
                {
                    Pose(p,false);Physics.SyncTransforms();
                    foreach(var a in groups)
                    {
                        int hitCount=0,total=0;
                        foreach(var tire in a.tires)
                        {
                            Vector3 center=tire.transform.TransformPoint(tire.sharedMesh.bounds.center);
                            var verts=tire.sharedMesh.vertices;
                            int stride=Mathf.Max(1,verts.Length/64);
                            for(int i=0;i<verts.Length;i+=stride)
                            {
                                Vector3 edge=tire.transform.TransformPoint(verts[i]);
                                Vector3 delta=edge-center;float len=delta.magnitude;
                                if(len<.0001f)continue;
                                total++;
                                foreach(var door in a.doorColliders)
                                {
                                    if(door.Raycast(new Ray(center,delta/len),out var hit,len)||
                                       door.Raycast(new Ray(edge,-delta/len),out hit,len))
                                    {hitCount++;break;}
                                }
                            }
                        }
                        sb.AppendLine(a.label+" door/tire radial samples at "+Mathf.RoundToInt(p*100)+"%: "+hitCount+"/"+total);
                    }
                }
            }
            finally{Physics.queriesHitBackfaces=backfaces;}
        }
        private void OnGUI()
        {
            float width=Mathf.Min(660,Screen.width-24);
            GUI.Box(new Rect(12,135,width,194),"");
            GUI.Label(new Rect(22,140,width-20,24),"F5: compare C5B5 / art pose (reset) | F7: animate | F8: report");
            GUI.Label(new Rect(22,165,width-20,24),"F9: doors | F10: static trial | F11: checkpoints | F12: trial doors");
            GUI.Label(new Rect(22,190,width-20,24),staticTrial?
                (trialDoorsClosed?"STATIC TRIAL — doors closed":"STATIC TRIAL — doors open")+ " (disconnected placement)":
                (doorOnly?"Door-only preview":DirectionLabel)+" | "+Mathf.RoundToInt(progress*100)+"%");
            GUI.Label(new Rect(22,215,width-20,24),"Sampled art pose scores (lower is better, not clearance):");
            GUI.Label(new Rect(22,239,width-20,90),report);
        }
    }
}
