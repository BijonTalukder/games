using TMPro;
using UnityEngine;

namespace LastDraw
{
    /// <summary>Hands the ammunition readout on the HUD to Jack's gun.</summary>
    public class AmmoLabelLink : MonoBehaviour
    {
        [SerializeField] private JackGun gun; [SerializeField] private TMP_Text label;
        private void Start() { if (gun != null) gun.SetAmmoLabel(label); }
    }
}
