using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastDraw
{
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private DuelManager duelManager;
        [SerializeField] private Transform visual;
        [SerializeField] private float shotKickAngle = 9f;
        [SerializeField] private float shotKickDuration = 0.18f;

        private Quaternion baseRotation;
        private Coroutine kickRoutine;

        private void Awake()
        {
            if (visual == null) visual = transform;
            baseRotation = visual.localRotation;
        }

        private void Update()
        {
            if (duelManager == null) return;

            if (IsTapStarted() && !IsPointerOverUI())
            {
                duelManager.HandlePlayerTap();
            }
        }

        public void PlayShot()
        {
            if (kickRoutine != null) StopCoroutine(kickRoutine);
            kickRoutine = StartCoroutine(Kick());
        }

        public void ResetForDuel()
        {
            StopAllCoroutines();
            kickRoutine = null;
            if (visual != null) visual.localRotation = baseRotation;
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

        private static bool IsTapStarted()
        {
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
            return Input.GetMouseButtonDown(0);
        }

        private static bool IsPointerOverUI()
        {
            if (EventSystem.current == null) return false;

            if (Input.touchCount > 0)
            {
                return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            }

            return EventSystem.current.IsPointerOverGameObject();
        }
    }
}
