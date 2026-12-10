using TMPro;
using UnityEngine;

namespace LastDraw
{
    /// <summary>Frame-rate probe: logs "[FPS] ..." to logcat every few seconds and shows a small readout. Real-time, ignores time scale.</summary>
    public class PerfProbe : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField, Min(1f)] private float windowSeconds = 3f;

        private float elapsed, worst, sum;
        private int frames;

        public float LastAverageFps { get; private set; }
        public float LastWorstFrameMs { get; private set; }

        [SerializeField] private int targetFps = 60;   // Android defaults to 30; the town scene needs to opt in (the duel scene sets 60 itself)
        private void Awake() { if (targetFps > 0) Application.targetFrameRate = targetFps; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt; sum += dt; frames++;
            if (dt > worst) worst = dt;
            if (elapsed < windowSeconds) return;
            LastAverageFps = frames / sum;
            LastWorstFrameMs = worst * 1000f;
            if (label != null) label.text = LastAverageFps.ToString("F0") + " FPS  (worst " + LastWorstFrameMs.ToString("F0") + " ms)";
            Debug.Log("[FPS] avg=" + LastAverageFps.ToString("F1") + " worstFrameMs=" + LastWorstFrameMs.ToString("F1") + " frames=" + frames);
            elapsed = sum = worst = 0f; frames = 0;
        }
    }
}
