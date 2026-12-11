using System;
using Hanger51.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hanger51.AircraftFramework
{
    // Isolated first-person test adapter. Reuses game movement and new Input System.
    [DefaultExecutionOrder(270)]
    public sealed class H51ManifestFirstPersonInteractor : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private H51ManifestFixture fixture;
        [SerializeField] private float distance = 2.6f, holdSeconds = .65f;
        private H51ManifestServiceTarget current;
        private float held;
        private bool consumed;
        private string feedback = "";
        private float feedbackUntil;
        public void Configure(FirstPersonController player, H51ManifestFixture owner)
        { controller = player; fixture = owner; }

        private void Clear()
        {
            if (current != null) current.Highlight(false,false);
            current = null; held = 0;
        }
        private void OnDisable() => Clear();

        private H51ManifestServiceTarget FindTarget(Camera camera)
        {
            // Respect occlusion; only skip the player's own capsule.
            var hits = Physics.RaycastAll(camera.transform.position, camera.transform.forward,
                distance, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform)) continue;
                var target = hit.collider.GetComponentInParent<H51ManifestServiceTarget>();
                if (target != null && target.Fixture == fixture) return target;
                if (!hit.collider.isTrigger) return null;
            }
            return null;
        }

        private void LateUpdate()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || controller == null || controller.PlayerCamera == null ||
                Cursor.lockState != CursorLockMode.Locked || fixture == null || !fixture.Ready)
            { Clear(); consumed = true; return; }
            if (!keyboard.eKey.isPressed) { consumed = false; held = 0; }
            var next = FindTarget(controller.PlayerCamera);
            if (next != current)
            {
                Clear();
                current = next;
                // Never transfer an in-progress key hold to another component.
                if (keyboard.eKey.isPressed && !keyboard.eKey.wasPressedThisFrame) consumed = true;
            }
            if (current == null) return;
            bool allowed = current.Allowed(out string reason);
            current.Highlight(true,allowed);
            if (keyboard.hKey.wasPressedThisFrame)
            { fixture.DemoWear(current.MountIndex); feedback = "Diagnostic wear applied."; feedbackUntil = Time.unscaledTime + 2; }
            if (!keyboard.eKey.isPressed || consumed) return;
            if (!allowed)
            {
                feedback = reason; feedbackUntil = Time.unscaledTime + 2.5f;
                held = 0; consumed = true; return;
            }
            held += Time.deltaTime;
            if (held < holdSeconds) return;
            bool ok = current.Act(out reason);
            feedback = ok ? "Service action started." : reason;
            feedbackUntil = Time.unscaledTime + 2.5f;
            held = 0; consumed = true;
        }

        // Display-only IMGUI: keyboard/mouse input is exclusively Input System.
        private void OnGUI()
        {
            if (fixture == null) return;
            var center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontSize = 15, wordWrap = true, normal = { textColor = Color.white } };
            GUI.Box(new Rect(Screen.width/2f-290,12,580,52),
                "STEP 191 — First-person component test\nWASD / Mouse | Hold E: service | C: crouch | Esc: release mouse");
            GUI.Label(new Rect(Screen.width/2f-12,Screen.height/2f-14,24,28), "+",center);
            if (current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                bool allowed = current.Allowed(out string reason);
                string label = allowed ? "Hold E — " + current.Label : current.Label + " — " + reason;
                var rect = new Rect(Screen.width/2f-275,Screen.height/2f+35,550,80);
                GUI.Box(rect, "");
                GUI.Label(rect,label + "\n" + fixture.Status(current.MountIndex) +
                    "\nH: apply diagnostic wear",center);
                if (held > 0)
                {
                    GUI.Box(new Rect(Screen.width/2f-100,rect.yMax+4,200,8),"");
                    var color = GUI.color; GUI.color = Color.green;
                    GUI.DrawTexture(new Rect(Screen.width/2f-100,rect.yMax+4,
                        200*Mathf.Clamp01(held/holdSeconds),8),Texture2D.whiteTexture);
                    GUI.color = color;
                }
            }
            if (Time.unscaledTime < feedbackUntil)
                GUI.Label(new Rect(Screen.width/2f-300,Screen.height-95,600,45),feedback,center);
        }
    }
}
