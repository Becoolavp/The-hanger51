using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hanger51.AircraftFramework
{
    [DefaultExecutionOrder(280)]
    public sealed class H51GroundPanelInteractor : MonoBehaviour
    {
        [SerializeField] private Camera walkCamera;
        private H51GroundAccessPanel current;
        private float held;
        private bool consumed;
        public void Configure(Camera camera){walkCamera=camera;}
        private void Clear(){if(current!=null)current.Highlight(false);current=null;held=0;}
        private void OnDisable()=>Clear();
        private H51GroundAccessPanel Find()
        {
            var hits=Physics.RaycastAll(walkCamera.transform.position,walkCamera.transform.forward,
                3.1f,~0,QueryTriggerInteraction.Collide);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits)
            {
                if(hit.collider.transform==transform||hit.collider.transform.IsChildOf(transform))continue;
                var panel=hit.collider.GetComponentInParent<H51GroundAccessPanel>();
                var proxy=hit.collider.GetComponent<H51GroundPanelTarget>();
                if(panel!=null)return panel;
                if(proxy!=null)return proxy.Panel;
                if(!hit.collider.isTrigger)return null;
            }
            return null;
        }
        private void LateUpdate()
        {
            var keyboard=Keyboard.current;
            if(keyboard==null||walkCamera==null||!walkCamera.enabled||Cursor.lockState!=CursorLockMode.Locked)
            {Clear();consumed=true;return;}
            if(!keyboard.eKey.isPressed){held=0;consumed=false;}
            var next=Find();
            if(next!=current)
            {
                Clear();current=next;
                if(keyboard.eKey.isPressed&&!keyboard.eKey.wasPressedThisFrame)consumed=true;
            }
            if(current==null)return;
            current.Highlight(true);
            if(current.Busy||!keyboard.eKey.isPressed||consumed){held=0;return;}
            held+=Time.deltaTime;
            if(held>=.65f){current.Toggle();held=0;consumed=true;}
        }
        private void OnGUI()
        {
            if(walkCamera==null||!walkCamera.enabled||Cursor.lockState!=CursorLockMode.Locked)return;
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=16};
            GUI.Label(new Rect(Screen.width*.5f-12,Screen.height*.5f-12,24,24),"+",style);
            if(current==null)return;
            var rect=new Rect(Screen.width*.5f-210,Screen.height*.5f+35,420,52);
            GUI.Box(rect,"");
            GUI.Label(rect,current.Busy?"Panel moving...":
                "Hold E — "+(current.Open?"Close ":"Open ")+current.Label,style);
            if(held>0)GUI.DrawTexture(new Rect(rect.x,rect.yMax+3,rect.width*Mathf.Clamp01(held/.65f),5),Texture2D.whiteTexture);
        }
    }
}
