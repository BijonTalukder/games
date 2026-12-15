using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Short pulses of vibration on a phone: a shot, a hit that lands, a head shot, a bullet that hits Jack. Does nothing in the editor.
    /// Handheld.Vibrate is referenced (and never called) so that the build asks for the vibration permission.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;
        /// <summary>How many pulses were asked for (tests).</summary>
        public static int Pulses { get; private set; }
        public static int LastMs { get; private set; }
        private static readonly bool never = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject vibrator; private static int sdk = -1;
#endif
        public static void Pulse(int ms, int strength = 160)
        {
            if (!Enabled) return;
            Pulses++; LastMs = ms;
            if (never) Handheld.Vibrate();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (vibrator == null)
                {
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT");
                }
                if (vibrator == null) return;
                if (sdk >= 26) { using (var fx = new AndroidJavaClass("android.os.VibrationEffect")) using (var e = fx.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, Mathf.Clamp(strength, 1, 255))) vibrator.Call("vibrate", e); }
                else vibrator.Call("vibrate", (long)ms);
            }
            catch (System.Exception) { Enabled = false; }
#endif
        }
    }
}
