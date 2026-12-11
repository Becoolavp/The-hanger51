using System;
using Hanger51.Player;
using Hanger51.Inventory;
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
        [SerializeField] private H51ManifestInventoryBridge inventoryBridge;
        [SerializeField] private InventoryUI inventoryUI;
        private H51ManifestServiceTarget current;
        public void ConfigureInventory(H51ManifestInventoryBridge bridge, InventoryUI ui)
        { inventoryBridge = bridge; inventoryUI = ui; }
        private bool Allowed(H51ManifestServiceTarget t, out string reason) =>
            inventoryBridge != null ? inventoryBridge.CanAct(t,out reason) : t.Allowed(out reason);
        private string Label(H51ManifestServiceTarget t) =>
            inventoryBridge != null ? inventoryBridge.Label(t) : t.Label;
        private bool Perform(H51ManifestServiceTarget t,out string reason) =>
            inventoryBridge != null ? inventoryBridge.Act(t,out reason) : t.Act(out reason);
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
                Cursor.lockState != CursorLockMode.Locked || (inventoryUI != null && inventoryUI.IsOpen) || fixture == null || !fixture.Ready)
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
            bool allowed = Allowed(current,out string reason);
            current.Highlight(true,allowed);
            if (keyboard.hKey.wasPressedThisFrame && (inventoryBridge == null ||
                (fixture.Installed(current.MountIndex) && string.IsNullOrEmpty(current.PointId))))
            { fixture.DemoWear(current.MountIndex); feedback = "Diagnostic wear applied."; feedbackUntil = Time.unscaledTime + 2; }
            if (inventoryBridge != null && keyboard.jKey.wasPressedThisFrame &&
                fixture.Installed(current.MountIndex) && string.IsNullOrEmpty(current.PointId))
            { fixture.DemoSealDamage(current.MountIndex); feedback = "Diagnostic seal damage applied."; feedbackUntil = Time.unscaledTime + 2; }
            if (!keyboard.eKey.isPressed || consumed) return;
            if (!allowed)
            {
                feedback = reason; feedbackUntil = Time.unscaledTime + 2.5f;
                held = 0; consumed = true; return;
            }
            held += Time.deltaTime;
            if (held < holdSeconds) return;
            bool ok = Perform(current,out reason);
            feedback = ok ? "Service action started." : reason;
            feedbackUntil = Time.unscaledTime + 2.5f;
            held = 0; consumed = true;
        }

        // Display-only IMGUI: keyboard/mouse input is exclusively Input System.
        private void OnGUI()
        {
            if (fixture == null || (inventoryUI != null && inventoryUI.IsOpen)) return;
            var center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontSize = 15, wordWrap = true, normal = { textColor = Color.white } };
            GUI.Box(new Rect(Screen.width/2f-330,12,660,68),
                inventoryBridge == null ?
                "STEP 191 — First-person component test\nWASD / Mouse | Hold E: service | C: crouch | Esc: release mouse" :
                "STEP 192 — Inventory and component service\nWASD / Mouse | Hold E: service | I: inventory | C: crouch\n" + inventoryBridge.Hud);
            if (inventoryUI == null)
                GUI.Label(new Rect(Screen.width/2f-12,Screen.height/2f-14,24,28), "+",center);
            if (current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                bool allowed = Allowed(current,out string reason);
                string label = allowed ? "Hold E — " + Label(current) : Label(current) + " — " + reason;
                var rect = new Rect(Screen.width/2f-310,Screen.height/2f+35,620,88);
                GUI.Box(rect, "");
                string status=inventoryBridge==null ? fixture.Status(current.MountIndex) : inventoryBridge.TargetStatus(current);
                string hint=inventoryBridge==null ? "\nH: apply diagnostic wear" :
                    fixture.Installed(current.MountIndex) && string.IsNullOrEmpty(current.PointId) ?
                    "\nH: wear | J: seal damage (cap)" : "";
                GUI.Label(rect,label + "\n" + status + hint,center);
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
