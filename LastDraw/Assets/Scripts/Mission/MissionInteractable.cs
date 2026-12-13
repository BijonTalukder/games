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
        /// <summary>Not one of the three things Jack must find: a memory, a detail of the place.</summary>
        public bool optional;
        /// <summary>Shown as something Jack remembers (warm flash).</summary>
        public bool memory;
        public float range = 1.4f;
        [TextArea] public string line;
        public bool Done { get; set; }
    }
}
