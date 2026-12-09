using System.Collections;
using UnityEngine;

namespace LastDraw
{
    public class EnemyAI : MonoBehaviour
    {
        [SerializeField] private DuelManager duelManager;
        [SerializeField] private Transform visual;
        [SerializeField] private Vector2 reactionTimeRange = new Vector2(0.28f, 0.55f);
        [SerializeField] private float shotKickAngle = 9f;
        [SerializeField] private float shotKickDuration = 0.18f;

        public Vector2 ReactionTimeRange => reactionTimeRange;
        public float LastReactionTime { get; private set; } = -1f;
        public bool IsReacting => reactionRoutine != null;

        private Quaternion baseRotation;
        private Coroutine reactionRoutine;
        private Coroutine kickRoutine;
        private int activeSession;

        private void Awake()
        {
            if (visual == null) visual = transform;
            baseRotation = visual.localRotation;
        }

        private void OnValidate()
        {
            reactionTimeRange.x = Mathf.Max(0f, reactionTimeRange.x);
            reactionTimeRange.y = Mathf.Max(reactionTimeRange.x, reactionTimeRange.y);
        }

        public float BeginReaction(DuelManager manager, int session)
        {
            duelManager = manager;
            activeSession = session;
            CancelReaction();

            float min = Mathf.Min(reactionTimeRange.x, reactionTimeRange.y);
            float max = Mathf.Max(reactionTimeRange.x, reactionTimeRange.y);
            LastReactionTime = Mathf.Max(0f, Random.Range(min, max));
            reactionRoutine = StartCoroutine(React(LastReactionTime));
            return LastReactionTime;
        }

        public void CancelReaction()
        {
            if (reactionRoutine != null)
            {
                StopCoroutine(reactionRoutine);
                reactionRoutine = null;
            }
        }

        public void PlayShot()
        {
            if (GetComponent<Gunfighter>() != null) return;   // the Animator drives the shot
            if (kickRoutine != null) StopCoroutine(kickRoutine);
            kickRoutine = StartCoroutine(Kick());
        }

        public void ResetForDuel()
        {
            CancelReaction();
            StopAllCoroutines();
            reactionRoutine = null;
            kickRoutine = null;
            LastReactionTime = -1f;
            activeSession = 0;
            if (visual != null) visual.localRotation = baseRotation;
        }

        private IEnumerator React(float reactionTime)
        {
            yield return new WaitForSeconds(reactionTime);

            reactionRoutine = null;
            if (duelManager != null) duelManager.NotifyEnemyFired(activeSession);
        }

        private IEnumerator Kick()
        {
            float elapsed = 0f;

            while (elapsed < shotKickDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / shotKickDuration);
                float angle = Mathf.Lerp(-shotKickAngle, 0f, progress);
                visual.localRotation = baseRotation * Quaternion.Euler(angle, 0f, 0f);
                yield return null;
            }

            visual.localRotation = baseRotation;
            kickRoutine = null;
        }
    }
}
