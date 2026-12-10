using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>UI button that switches scene (Exploration <-> Quick Draw demo). Cleans up time scale and input so nothing leaks across.</summary>
    [RequireComponent(typeof(Button))]
    public class SceneButton : MonoBehaviour
    {
        [SerializeField] private string sceneName = "DuelScene";

        private static bool loading;

        public string TargetScene => sceneName;

        private void Awake()
        {
            loading = false;
            GetComponent<Button>().onClick.AddListener(Go);
        }

        public void Go()
        {
            if (loading) return;           // ignore double taps
            loading = true;
            Time.timeScale = 1f;           // never carry a slow-motion scale into the next scene
            Time.fixedDeltaTime = 0.02f;
            InputGate.Block();
            SceneManager.LoadScene(sceneName);
        }
    }
}
