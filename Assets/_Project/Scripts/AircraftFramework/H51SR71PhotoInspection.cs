using Hanger51.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hanger51.AircraftFramework
{
    // Optional visual inspection views. No aircraft controls, only camera viewing.
    public sealed class H51SR71PhotoInspection : MonoBehaviour
    {
        [SerializeField] private Camera walkCamera;
        [SerializeField] private Transform model;
        private Camera photo;
        private FirstPersonController controller;
        private int mode;
        [SerializeField] private bool orthographicComparison;
        [SerializeField] private Bounds comparisonBounds;
        [SerializeField] private string heading="STEP 193B — Exterior visual inspection";
        public void Configure(Camera c,Transform m,string label=null,bool orthographic=false)
        {
            walkCamera=c;model=m;if(!string.IsNullOrEmpty(label))heading=label;
            orthographicComparison=orthographic;
            if(orthographic && m!=null)
            {
                var rs=m.GetComponentsInChildren<Renderer>();
                if(rs.Length>0){comparisonBounds=rs[0].bounds;foreach(var r in rs)comparisonBounds.Encapsulate(r.bounds);}
            }
        }
        private void Start()
        {
            controller=GetComponent<FirstPersonController>();
            if(walkCamera==null||model==null){enabled=false;return;}
            photo=new GameObject("SR71 visual inspection camera").AddComponent<Camera>();
            photo.CopyFrom(walkCamera);
            photo.enabled=false;
        }
        private void Update()
        {
            var k=Keyboard.current;
            if(k==null||photo==null)return;
            if(k.f6Key.wasPressedThisFrame)
            {
                mode=(mode+1)%5;
                if(mode==0)
                {
                    photo.enabled=false;walkCamera.enabled=true;
                    if(controller!=null)controller.SetExternalInputBlocked(false);
                    return;
                }
                if(controller!=null)controller.SetExternalInputBlocked(true);
                walkCamera.enabled=false;photo.enabled=true;
                var renderers=model.GetComponentsInChildren<Renderer>();
                if(renderers.Length==0)return;
                Bounds b=renderers[0].bounds;
                foreach(var r in renderers)b.Encapsulate(r.bounds);
                if(orthographicComparison && comparisonBounds.size.sqrMagnitude>0)b=comparisonBounds;
                var nose=model.GetComponentsInChildren<Transform>();
                Transform front=null;
                foreach(var t in nose)if(t.name=="SR71_Canopy_Front_Frame"){front=t;break;}
                // Mesh origins can be at zero; use renderer bounds for forward direction.
                Vector3 f=front==null?Vector3.forward:
                    Vector3.ProjectOnPlane(front.GetComponent<Renderer>().bounds.center-b.center,Vector3.up).normalized;
                if(f.sqrMagnitude<.1f)f=Vector3.forward;
                Vector3 side=Vector3.Cross(Vector3.up,f);
                Vector3 offset=mode==1?f*26+side*19+Vector3.up*13:
                    mode==2?f*1+Vector3.up*39:
                    mode==3?side*34+Vector3.up*5:-f*24+side*17+Vector3.up*8;
                if(orthographicComparison)
                {
                    offset=mode==1?f*40:mode==2?Vector3.up*45:mode==3?side*45:-f*40;
                    photo.orthographic=true;
                    float length=Mathf.Abs(f.x)*b.size.x+Mathf.Abs(f.z)*b.size.z;
                    float span=Mathf.Abs(side.x)*b.size.x+Mathf.Abs(side.z)*b.size.z;
                    float horizontal=mode==3?length:span;
                    float vertical=mode==2?length:b.size.y;
                    photo.orthographicSize=1.12f*Mathf.Max(vertical*.5f,horizontal*.5f/Mathf.Max(.1f,photo.aspect));
                }
                photo.transform.position=b.center+offset;
                if(mode==2)photo.transform.rotation=Quaternion.LookRotation(b.center-photo.transform.position,f);
                else photo.transform.LookAt(b.center);
                photo.fieldOfView=48;
            }
        }
        private void OnGUI()
        {
            GUI.Box(new Rect(12,12,460,52),heading+"\nF6: cycle walkaround / front / top / side / rear"+(orthographicComparison?" (orthographic)":""));
        }
        private void OnDestroy(){if(photo!=null)Destroy(photo.gameObject);}
    }
}
