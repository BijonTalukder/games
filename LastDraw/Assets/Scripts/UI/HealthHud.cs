using UnityEngine;
using UnityEngine.UI;

namespace LastDraw
{
    /// <summary>Two health bars that follow the duelists' Gunfighter health (unscaled time so slow motion never freezes the HUD).</summary>
    public class HealthHud : MonoBehaviour
    {
        [SerializeField] private Gunfighter player;
        [SerializeField] private Gunfighter enemy;
        [SerializeField] private Image playerFill;
        [SerializeField] private Image enemyFill;
        [SerializeField, Min(0.1f)] private float smoothing = 6f;

        public float PlayerFillAmount => playerFill != null ? playerFill.fillAmount : 1f;
        public float EnemyFillAmount => enemyFill != null ? enemyFill.fillAmount : 1f;

        private void Update()
        {
            Follow(playerFill, player);
            Follow(enemyFill, enemy);
        }

        private void Follow(Image fill, Gunfighter fighter)
        {
            if (fill == null || fighter == null) return;
            float target = fighter.MaxHealth > 0f ? fighter.Health / fighter.MaxHealth : 0f;
            fill.fillAmount = Mathf.MoveTowards(fill.fillAmount, target, smoothing * Time.unscaledDeltaTime);
        }
    }
}
