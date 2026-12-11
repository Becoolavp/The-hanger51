using System;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hanger51.AircraftFramework
{
    // Game-art-only preview: an illustrative rigid fold, not real aircraft
    // actuation, operating logic, mechanical geometry or a fit certification.
    public sealed class H51GearVisualPreview : MonoBehaviour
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
            public Quaternion[] doorClosed;
            public VisualLink[] links;
        }
        [SerializeField] private Assembly[] groups;
        [SerializeField] private MeshCollider[] shell;
        private float progress,target;
        private bool doorOnly;
        private string report="F8 checks sampled tire fit; not complete clearance validation.";
        public void Configure(Assembly[] value,MeshCollider[] skins)
        {
            groups=value;shell=skins;
            foreach(var a in groups)
            {
                a.gearDown=a.gear.rotation;
                a.doorClosed=a.doors.Select(t=>t.rotation).ToArray();
            }
        }
        public void ApplyDeployedForSetup()=>Pose(0,false);
        private void Awake()
        {
            if(groups==null||groups.Length!=3){enabled=false;return;}
            Pose(0,false);
        }
        private void Pose(float p,bool onlyDoors)
        {
            foreach(var a in groups)
            {
                float fold=onlyDoors?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(p/.75f));
                float close=onlyDoors?Mathf.SmoothStep(0,1,p):
                    Mathf.SmoothStep(0,1,Mathf.Clamp01((p-.75f)/.25f));
                a.gear.rotation=Quaternion.AngleAxis(a.foldAngle*fold,a.foldAxis)*a.gearDown;
                for(int i=0;i<a.doors.Length;i++)
                    a.doors[i].rotation=a.doorClosed[i]*
                        Quaternion.AngleAxis(a.openAngles[i]*(1-close),Vector3.forward);
                if(a.links!=null)foreach(var link in a.links)link.UpdatePose();
            }
        }
        private void Update()
        {
            var k=Keyboard.current;
            if(k==null||Cursor.lockState!=CursorLockMode.Locked)return;
            if(k.f7Key.wasPressedThisFrame)
            {
                if(doorOnly){doorOnly=false;progress=0;target=1;Pose(0,false);}
                else target=target>.5f?0:1;
            }
            if(k.f9Key.wasPressedThisFrame)
            {
                if(!doorOnly){doorOnly=true;progress=0;target=1;Pose(0,true);}
                else target=target>.5f?0:1;
            }
            if(k.f8Key.wasPressedThisFrame)Audit();
            float next=Mathf.MoveTowards(progress,target,Time.deltaTime/4f);
            // Pose is deterministic and reverses without cumulative transform drift.
            if(!Mathf.Approximately(next,progress)){progress=next;Pose(progress,doorOnly);}
        }
        private void Audit()
        {
            // Discrete samples of the existing tire meshes only. The bay AABB
            // is a coarse optimistic envelope. A pass is not actual clearance.
            // No real dimensions, load analysis, operational aircraft geometry
            // or mechanism are inferred from these game meshes.
            var sb=new StringBuilder("C4 sampled GAME-MESH checks (not fit proof)\n");
            Physics.SyncTransforms();
            foreach(var a in groups)
            {
                var final=Quaternion.AngleAxis(a.foldAngle,a.foldAxis)*a.gearDown;
                var current=a.gear.rotation;
                var bay=a.bay.bounds;
                int samples=0,outside=0,crossings=0;
                foreach(var tire in a.tires)
                {
                    var vertices=tire.sharedMesh.vertices;
                    int stride=Mathf.Max(1,vertices.Length/96);
                    for(int i=0;i<vertices.Length;i+=stride)
                    {
                        Vector3 local=Quaternion.Inverse(current)*
                            (tire.transform.TransformPoint(vertices[i])-a.gear.position);
                        Vector3 last=a.gear.position+a.gearDown*local;
                        samples++;
                        for(int step=1;step<=24;step++)
                        {
                            float t=step/24f;
                            Vector3 next=a.gear.position+
                                (Quaternion.AngleAxis(a.foldAngle*t,a.foldAxis)*a.gearDown)*local;
                            Vector3 delta=next-last;
                            float length=delta.magnitude;
                            if(length>.0001f)
                            {
                                foreach(var skin in shell)
                                {
                                    if(skin==null)continue;
                                    RaycastHit hit;
                                    if(skin.Raycast(new Ray(last,delta/length),out hit,length)||
                                       skin.Raycast(new Ray(next,-delta/length),out hit,length))
                                    {crossings++;break;}
                                }
                            }
                            last=next;
                        }
                        if(!bay.Contains(a.gear.position+final*local))outside++;
                    }
                }
                sb.Append(a.label).Append(": ").Append(outside>0||crossings>0?"REVIEW":"No sampled issue")
                    .Append(" | outside ").Append(outside).Append("/").Append(samples)
                    .Append(" | skin crossings ").Append(crossings).Append('\n');
            }
            report=sb.ToString();
            Debug.Log(report);
        }
        private void OnGUI()
        {
            GUI.Box(new Rect(12,135,Mathf.Min(580,Screen.width-24),155),"");
            GUI.Label(new Rect(22,140,Mathf.Min(560,Screen.width-44),24),
                "F7: artistic gear cycle | F8: sampled fit report | F9: doors only");
            GUI.Label(new Rect(22,165,Mathf.Min(560,Screen.width-44),22),
                (doorOnly?"Door-only test (gear remains down)":"Suspended visual preview")+
                " | "+Mathf.RoundToInt(progress*100)+"%");
            GUI.Label(new Rect(22,190,Mathf.Min(560,Screen.width-44),94),report);
        }
    }
}
