using UnityEngine;

namespace LastDraw
{
    /// <summary>Something Jack can examine inside the house (photograph, letter, loose floorboard) or the way out.</summary>
    public class MissionInteractable : MonoBehaviour
    {
        public string id;
        public string label;
        public string flag;
        public bool isExit;
        public float range = 1.4f;
        [TextArea] public string line;
        public bool Done { get; set; }
    }
}
