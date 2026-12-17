using UnityEngine;
using UnityEngine.EventSystems;

namespace LastDraw
{
    /// <summary>
    /// Single source of exploration input: left virtual joystick, right-side swipe look, SPRINT / JUMP / DUCK buttons.
    /// Keyboard and mouse mirror the same inputs in the editor. Tests can drive it through the Override* members.
    /// </summary>
    public class ExplorationControls : MonoBehaviour
    {
        [SerializeField] private VirtualJoystick joystick;
        [SerializeField] private LookArea lookArea;
        [SerializeField] private bool useKeyboardFallback = true;

        private bool jumpQueued, fireQueued;
        private bool sprintLatched;
        private bool duckToggled;
        private float idleTime;

        /// <summary>Seconds without movement input before a latched sprint switches itself off.</summary>
        private const float SprintReleaseDelay = 0.2f;

        private void Update()
        {
            // SPRINT rule (one place): a latched sprint, the stick pushed to its edge, or Shift. The latch ends when the player stops moving.
            if (sprintLatched)
            {
                idleTime = Move.sqrMagnitude < 0.0025f ? idleTime + Time.unscaledDeltaTime : 0f;
                if (idleTime > SprintReleaseDelay) { sprintLatched = false; idleTime = 0f; }
            }
            else idleTime = 0f;
        }

        public Vector2? OverrideMove;
        public Vector2 OverrideLook;
        /// <summary>Tests / keyboard: zoom input in pinch pixels.</summary>
        public float OverrideZoom;
        public float ConsumeZoom()
        {
            float z = OverrideZoom; OverrideZoom = 0f;
            if (lookArea != null) z += lookArea.ConsumePinch();
            if (useKeyboardFallback) z += Input.mouseScrollDelta.y * 60f;
            return InputGate.IsBlocked ? 0f : z;
        }

        /// <summary>Move input, length 0..1 (x = strafe, y = forward).</summary>
        public Vector2 Move
        {
            get
            {
                if (InputGate.IsBlocked) return Vector2.zero;
                Vector2 v = OverrideMove.HasValue ? OverrideMove.Value : joystick != null ? joystick.Value : Vector2.zero;
                if (useKeyboardFallback && !OverrideMove.HasValue)
                {
                    Vector2 k = new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                                            (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
                    if (k.sqrMagnitude > 0f) v = k;
                }
                // AUTO RUN: with the stick at rest Jack keeps running; the stick still steers, and pulling it back stops him
                if (autoRun) { if (v.y < -0.5f) autoRun = false; else if (v.sqrMagnitude < 0.01f) v = new Vector2(0f, 1f); }
                return Vector2.ClampMagnitude(v, 1f);
            }
        }
        private bool autoRun, aimQueued, reloadQueued, throwQueued;
        public void QueueThrow() => throwQueued = true;
        public bool ConsumeThrow() { bool t = throwQueued || (useKeyboardFallback && Input.GetKeyDown(KeyCode.G)); throwQueued = false; return t && !InputGate.IsBlocked; }
        public void QueueReload() => reloadQueued = true;
        public bool ConsumeReload() { bool r = reloadQueued || (useKeyboardFallback && Input.GetKeyDown(KeyCode.R)); reloadQueued = false; return r && !InputGate.IsBlocked; }
        public void QueueAim() => aimQueued = true;
        public bool ConsumeAim() { bool a = aimQueued; aimQueued = false; return a && !InputGate.IsBlocked; }
        public bool AutoRun => autoRun;
        public void ToggleAutoRun() => autoRun = !autoRun;
        public void SetAutoRun(bool on) => autoRun = on;

        /// <summary>
        /// One sprint rule for every input: the SPRINT button latches it on (tap again to turn off, or it ends when you stop),
        /// pushing the joystick to its edge also sprints, and Shift sprints on keyboard. The mover only ever reads this property.
        /// </summary>
        public bool Sprint => !InputGate.IsBlocked && (sprintLatched || (joystick != null && joystick.AtEdge) || (useKeyboardFallback && Input.GetKey(KeyCode.LeftShift)));
        public bool SprintLatched => sprintLatched;

        public bool DuckHeld => duckToggled || (useKeyboardFallback && Input.GetKey(KeyCode.C));

        public void SetSprint(bool on) { sprintLatched = on; idleTime = 0f; }
        public void ToggleSprint() => SetSprint(!sprintLatched);
        public void QueueJump() => jumpQueued = true;
        public void QueueFire() => fireQueued = true;
        /// <summary>True once per fire press (button or F key).</summary>
        public bool ConsumeFire() { bool f = fireQueued || (useKeyboardFallback && Input.GetKeyDown(KeyCode.F)); fireQueued = false; return f && !InputGate.IsBlocked; }
        public void ToggleDuck() => duckToggled = !duckToggled;
        public void SetDuck(bool on) => duckToggled = on;

        /// <summary>True once per jump press.</summary>
        public bool ConsumeJump()
        {
            bool j = jumpQueued || (useKeyboardFallback && Input.GetKeyDown(KeyCode.Space));
            jumpQueued = false;
            return j && !InputGate.IsBlocked;
        }

        /// <summary>Accumulated look delta (pixels) since the last call.</summary>
        public Vector2 ConsumeLook()
        {
            Vector2 d = OverrideLook;
            OverrideLook = Vector2.zero;
            if (lookArea != null) d += lookArea.Consume();
            if (InputGate.IsBlocked) return Vector2.zero;
            d = Vector2.ClampMagnitude(d, 150f);          // one frame never turns the view by more than about 16 degrees, whatever the finger did
            if (useKeyboardFallback && Input.GetMouseButton(1) && !EventSystemBusy())
                d += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
            return d;
        }

        private static bool EventSystemBusy() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
