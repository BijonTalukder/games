using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LastDraw
{
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private DuelManager duelManager;
        [SerializeField] private Transform visual;
        [Tooltip("When off, only the SHOOT button fires (a stray tap cannot cause a false start).")]
        [SerializeField] private bool tapAnywhere = true;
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
            if (duelManager.IntroPlaying || !tapAnywhere) return;

            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began && !IsPointerOverUI(touch.fingerId))
                    {
                        duelManager.HandlePlayerTap();
                        return;
                    }
                }
                return;
            }

            if (Input.GetMouseButtonDown(0) && !IsPointerOverUI(-1))
            {
                duelManager.HandlePlayerTap();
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

        private static bool IsPointerOverUI(int pointerId)
        {
            if (EventSystem.current == null) return false;
            if (pointerId >= 0) return EventSystem.current.IsPointerOverGameObject(pointerId);
            return EventSystem.current.IsPointerOverGameObject();
        }
    }
}
