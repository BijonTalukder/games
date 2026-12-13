using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>Circular on-screen button for exploration: SPRINT (toggle, ends when you stop), JUMP (tap), DUCK (toggle).</summary>
    public class ExplorationButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public enum Kind { Sprint, Jump, Duck, Fire, AutoRun }

        [SerializeField] private Kind kind;
        [SerializeField] private ExplorationControls controls;
        [SerializeField] private Image tintTarget;
        [SerializeField] private Color idleTint = Color.white;
        [SerializeField] private Color activeTint = new Color(1f, 0.85f, 0.45f);

        private int pointerId = int.MinValue;

        public Kind ButtonKind => kind;

        public void OnPointerDown(PointerEventData e)
        {
            if (controls == null) return;
            pointerId = e.pointerId;
            switch (kind)
            {
                case Kind.Sprint: controls.ToggleSprint(); break;
                case Kind.Jump: controls.QueueJump(); break;
                case Kind.Duck: controls.ToggleDuck(); break;
                case Kind.Fire: controls.QueueFire(); break;
                case Kind.AutoRun: controls.ToggleAutoRun(); break;
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            pointerId = int.MinValue;
        }

        private void OnDisable() => pointerId = int.MinValue;

        private void Update()
        {
            if (tintTarget == null || controls == null) return;
            bool on = kind == Kind.Duck ? controls.DuckHeld : kind == Kind.Sprint ? controls.Sprint : kind == Kind.AutoRun ? controls.AutoRun : pointerId != int.MinValue;
            tintTarget.color = on ? activeTint : idleTint;
        }
    }
}
