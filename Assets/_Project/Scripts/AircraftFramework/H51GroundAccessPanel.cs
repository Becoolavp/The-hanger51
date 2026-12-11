using UnityEngine;

namespace Hanger51.AircraftFramework
{
    // Art-only hinged inspection panel. No removal, inventory or real aircraft procedure.
    public sealed class H51GroundAccessPanel : MonoBehaviour
    {
        [SerializeField] private Transform hinge;
        [SerializeField] private float direction=1;
        [SerializeField] private string panelName;
        private Quaternion closed;
        private float progress;
        private bool open;
        private Renderer surface;
        private MaterialPropertyBlock original;
        public string Label => panelName;
        public bool Open => open;
        public bool Busy => Mathf.Abs(progress-(open?1:0))>.001f;
        public void Configure(Transform h,float sign,string name)
        { hinge=h;direction=sign;panelName=name; }
        private void Awake()
        {
            closed=hinge.localRotation;
            surface=GetComponent<Renderer>();
        }
        public void Toggle(){if(!Busy)open=!open;}
        private void Update()
        {
            progress=Mathf.MoveTowards(progress,open?1:0,Time.deltaTime/.85f);
            hinge.localRotation=closed*Quaternion.AngleAxis(direction*105f*Mathf.SmoothStep(0,1,progress),Vector3.forward);
        }
        public void Highlight(bool on)
        {
            if(surface==null)return;
            if(on)
            {
                if(original==null){original=new MaterialPropertyBlock();surface.GetPropertyBlock(original);}
                var block=new MaterialPropertyBlock();surface.GetPropertyBlock(block);
                block.SetColor("_BaseColor",Busy?new Color(.9f,.55f,.2f):new Color(.25f,.70f,.35f));
                surface.SetPropertyBlock(block);
            }
            else if(original!=null){surface.SetPropertyBlock(original);original=null;}
        }
        private void OnDisable()=>Highlight(false);
    }
}
