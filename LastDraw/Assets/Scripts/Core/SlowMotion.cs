using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Cinematic slow motion. Requests are eased with unscaled time and always fall back to 1x.
    /// The helper object lives in the scene, so a scene transition also restores the time scale.
    /// </summary>
    public static class SlowMotion
    {
        public const float BaseFixedDeltaTime = 0.02f;
        private static Runner runner;

        public static bool IsActive => runner != null && runner.Active;

        public static void Request(float scale, float holdSeconds, float easeIn = 0.06f, float easeOut = 0.45f)
        {
            scale = Mathf.Clamp(scale, 0.03f, 1f);
            if (runner == null)
            {
                var go = new GameObject("SlowMotion") { hideFlags = HideFlags.HideInHierarchy };
                runner = go.AddComponent<Runner>();
            }
            runner.Push(scale, holdSeconds, easeIn, easeOut);
        }

        /// <summary>Restores normal speed immediately (duel start, restart, teardown).</summary>
        public static void ResetImmediate()
        {
            if (runner != null) runner.Clear();
            Time.timeScale = 1f;
            Time.fixedDeltaTime = BaseFixedDeltaTime;
        }

        private sealed class Runner : MonoBehaviour
        {
            private float current = 1f;
            private float lowest = 1f;
            private float holdUntil;
            private float easeIn = 0.06f;
            private float easeOut = 0.45f;

            public bool Active => current < 0.999f || Time.unscaledTime < holdUntil;

            public void Push(float scale, float hold, float easeInTime, float easeOutTime)
            {
                lowest = Mathf.Min(lowest, scale);
                holdUntil = Mathf.Max(holdUntil, Time.unscaledTime + Mathf.Max(0f, hold));
                easeIn = Mathf.Max(0.01f, easeInTime);
                easeOut = Mathf.Max(0.01f, easeOutTime);
            }

            public void Clear()
            {
                current = 1f;
                lowest = 1f;
                holdUntil = 0f;
            }

            private void Update()
            {
                bool holding = Time.unscaledTime < holdUntil;
                float target = holding ? lowest : 1f;
                float depth = 1f - lowest;
                float speed = depth / (target < current ? easeIn : easeOut);
                current = Mathf.MoveTowards(current, target, Mathf.Max(0.0001f, speed) * Time.unscaledDeltaTime);
                if (!holding && current >= 0.999f)
                {
                    Clear();
                }

                Time.timeScale = current;
                Time.fixedDeltaTime = BaseFixedDeltaTime * Mathf.Max(0.05f, current);
            }

            private void OnDisable() => Restore();
            private void OnDestroy() => Restore();

            private void Restore()
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = BaseFixedDeltaTime;
            }
        }
    }
}
