using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Drives the face blendshapes authored in Blender on the Sheriff/Outlaw meshes (one shape per expression, plus Blink and Talk).
    /// Blinks on its own, talks while dialogue is open (Jack) and follows the NPC awareness state.
    /// </summary>
    public class FaceController : MonoBehaviour
    {
        public enum Mood { Neutral, Happy, Laugh, Sad, Angry, Surprised, Fear, Confused, Skeptical, Disgusted, Determined, Wink }
        const int MoodCount = 12;

        public Mood Current;
        public bool Talking;
        public bool AutoDialogue;            // Jack: talk while the dialogue UI is up, look determined once the town is alerted
        public float Blink { get; private set; }
        public Mood Shown { get; private set; }

        SkinnedMeshRenderer smr; readonly int[] idx = new int[MoodCount]; readonly float[] w = new float[MoodCount];
        int iBlink = -1, iTalk = -1; float talk, nextBlink, blinkT = -1f, flash; Mood flashMood;
        MissionNpc npc; Gunfighter fighter;

        public static FaceController Ensure(GameObject root, bool autoDialogue = false)
        {
            var f = root.GetComponent<FaceController>(); if (f == null) f = root.AddComponent<FaceController>();
            f.AutoDialogue = autoDialogue; return f;
        }

        void Awake()
        {
            npc = GetComponent<MissionNpc>(); fighter = GetComponent<Gunfighter>();
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && s.sharedMesh.GetBlendShapeIndex("Blink") >= 0) { smr = s; break; }
            if (smr == null) return;
            var m = smr.sharedMesh;
            for (int i = 0; i < MoodCount; i++) idx[i] = i == 0 ? -1 : m.GetBlendShapeIndex(((Mood)i).ToString());
            iBlink = m.GetBlendShapeIndex("Blink"); iTalk = m.GetBlendShapeIndex("Talk");
            nextBlink = Time.time + Random.Range(1f, 3f);
        }

        /// <summary>Holds a mood for a moment (e.g. fear when hit), then returns to the automatic mood.</summary>
        public void Flash(Mood m, float seconds) { flashMood = m; flash = seconds; }

        Mood AutoMood()
        {
            if (npc != null)
                switch (npc.State)
                {
                    case Awareness.Suspicious: return Mood.Skeptical;
                    case Awareness.Warned: case Awareness.Pursuing: case Awareness.Shooting: return Mood.Angry;
                    default: return Current;
                }
            if (fighter != null && Current == Mood.Neutral) return fighter.GunsDrawn ? Mood.Angry : Mood.Determined;
            if (AutoDialogue && Current == Mood.Neutral && MissionNpc.AreaAlert) return Mood.Determined;
            return Current;
        }

        void LateUpdate()
        {
            if (smr == null) return;
            bool dead = (npc != null && npc.IsDead) || (fighter != null && fighter.IsDead);
            Shown = dead ? Mood.Neutral : flash > 0f ? flashMood : AutoMood(); flash -= Time.deltaTime;
            bool talking = (Talking || (AutoDialogue && InputGate.IsBlocked)) && !dead;
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            for (int i = 1; i < MoodCount; i++) { w[i] = Mathf.Lerp(w[i], (int)Shown == i ? 1f : 0f, k); Set(idx[i], w[i]); }
            float talkTarget = talking ? 0.25f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 11f)) * (0.6f + 0.4f * Mathf.Sin(Time.time * 4.3f)) : 0f;
            talk = Mathf.Lerp(talk, talkTarget, 1f - Mathf.Exp(-20f * Time.deltaTime));
            // blink: quick close/open every few seconds; dead characters keep their eyes shut
            if (blinkT < 0f && Time.time >= nextBlink) blinkT = 0f;
            float b = 0f;
            if (blinkT >= 0f)
            {
                blinkT += Time.deltaTime; b = blinkT < 0.07f ? blinkT / 0.07f : Mathf.Clamp01(1f - (blinkT - 0.07f) / 0.12f);
                if (blinkT > 0.19f) { blinkT = -1f; nextBlink = Time.time + Random.Range(1.8f, 4.5f); }
            }
            // expressions that already move the lids get a smaller blink so the lids do not overshoot
            float lidBusy = Mathf.Max(w[(int)Mood.Laugh] * 0.75f, w[(int)Mood.Sad] * 0.4f, w[(int)Mood.Wink] * 0.5f);
            Blink = dead ? 1f : b * (1f - lidBusy);
            Set(iBlink, Blink); Set(iTalk, talk);
        }

        void Set(int i, float v) { if (i >= 0) smr.SetBlendShapeWeight(i, Mathf.Clamp01(v) * 100f); }

        /// <summary>Test hook: current weight (0..1) of a named shape, or -1 when the mesh does not have it.</summary>
        public float Weight(string shape) { int i = smr != null ? smr.sharedMesh.GetBlendShapeIndex(shape) : -1; return i >= 0 ? smr.GetBlendShapeWeight(i) / 100f : -1f; }
    }
}
