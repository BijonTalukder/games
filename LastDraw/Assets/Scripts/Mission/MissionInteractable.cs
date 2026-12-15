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
        /// <summary>Only offered once this story flag is set (a letter to deliver, for example).</summary>
        public string requires = "";
        /// <summary>One of the eight Miller keepsakes.</summary>
        public bool keepsake;
        public float range = 1.4f;
        [TextArea] public string line;
        public bool Done { get; set; }
    }
}
