using UnityEngine;
using UnityEngine.InputSystem;

namespace Hanger51.AircraftFramework
{
    [DefaultExecutionOrder(285)]
    public sealed class H51InspectionStairControls : MonoBehaviour
    {
        [SerializeField] private Camera walkCamera;
        [SerializeField] private H51InspectionStairs stairs;
        private bool nearby,blocked;
        public void Configure(Camera c,H51InspectionStairs s){walkCamera=c;stairs=s;}
        private void LateUpdate()
        {
            nearby=false;blocked=false;
            var k=Keyboard.current;
            if(k==null||stairs==null||walkCamera==null||!walkCamera.enabled||
                Cursor.lockState!=CursorLockMode.Locked)return;
            var feet=transform.position;
            nearby=feet.y<.4f && Vector3.Distance(feet+Vector3.up,stairs.Handle)<2.5f;
            if(!nearby||!k.fKey.isPressed)return;
            float x=(k.rightArrowKey.isPressed?1:0)-(k.leftArrowKey.isPressed?1:0);
            float z=(k.upArrowKey.isPressed?1:0)-(k.downArrowKey.isPressed?1:0);
            Vector3 move=Vector3.ClampMagnitude(stairs.transform.right*x+stairs.transform.forward*z,1)
                *1.1f*Time.deltaTime;
            float turn=((k.rKey.isPressed?1:0)-(k.qKey.isPressed?1:0))*40f*Time.deltaTime;
            blocked=!stairs.TryMove(move,turn);
        }
        private void OnGUI()
        {
            if(!nearby)return;
            GUI.Box(new Rect(12,76,410,48),blocked?
                "Inspection stairs: path blocked\nRelease F to park; move around the stairs":
                "Hold F + arrows: push | F + Q/R: turn\nRelease F: park | W/A/S/D: walk up");
        }
    }
}
