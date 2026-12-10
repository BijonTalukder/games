using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Short input quiet period around scene changes. A finger that is still down on the button that triggered the
    /// transition must not aim, move the camera or press anything in the next scene.
    /// </summary>
    public static class InputGate
    {
        private static float blockedUntil;

        public static bool IsBlocked => Time.unscaledTime < blockedUntil;

        public static void Block(float seconds = 0.35f) => blockedUntil = Time.unscaledTime + seconds;

        public static void Clear() => blockedUntil = 0f;
    }
}
