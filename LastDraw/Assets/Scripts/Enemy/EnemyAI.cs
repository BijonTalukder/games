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

        private Quaternion baseRotation;
        private Coroutine reactionRoutine;
        private Coroutine kickRoutine;
        private int activeSession;

        private void Awake()
        {
            if (visual == null) visual = transform;
            baseRotation = visual.localRotation;
        }

        public void BeginReaction(DuelManager manager, int session)
        {
            duelManager = manager;
            activeSession = session;
            CancelReaction();
            reactionRoutine = StartCoroutine(React());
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
            if (kickRoutine != null) StopCoroutine(kickRoutine);
            kickRoutine = StartCoroutine(Kick());
        }

        public void ResetForDuel()
        {
            CancelReaction();
            StopAllCoroutines();
            kickRoutine = null;
            if (visual != null) visual.localRotation = baseRotation;
        }

        private IEnumerator React()
        {
            float reactionTime = Random.Range(reactionTimeRange.x, reactionTimeRange.y);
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
