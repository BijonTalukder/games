using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// The Dust Creek valley of Mission 01, in one place: the town, the road with its three branches, the forest footpaths
    /// and the landmarks. The scene builder lays the world out from these points and the map / mission read the same ones.
    /// </summary>
    public static class WorldLayout
    {
        public static readonly Vector2 Min = new Vector2(-105f, -33f), Max = new Vector2(105f, 212f);

        public static readonly Vector3 Crossroads = new Vector3(10f, 0f, 62f);
        public static readonly Vector3 Farm = new Vector3(0f, 0f, 108f);
        public static readonly Vector3 Windmill = new Vector3(-11f, 0f, 113f);
        public static readonly Vector3 Bridge = new Vector3(76f, 0f, 74f);
        public static readonly Vector3 Wagon = new Vector3(96f, 0f, 78f);
        public static readonly Vector3 Camp = new Vector3(-66f, 0f, 76f);
        public static readonly Vector3 BurntTree = new Vector3(14f, 0f, 146f);
        public static readonly Vector3 Well = new Vector3(-22f, 0f, 160f);
        public static readonly Vector3 Graves = new Vector3(-14f, 0f, 169f);
        public static readonly Vector3 HunterBlind = new Vector3(58f, 0f, 180f);
        public static readonly Vector3 House = new Vector3(-58f, 0f, 192f);
        public static readonly Vector3 HouseDoor = new Vector3(-49f, 0f, 192f);

        /// <summary>The wagon road: out of town to the crossroads, then north (farm), east (bridge) and west (camp).</summary>
        public static readonly Vector3[][] Roads =
        {
            new[] { new Vector3(0f, 0f, -31f), new Vector3(0f, 0f, 12f), new Vector3(8f, 0f, 30f), new Vector3(10f, 0f, 46f), Crossroads },
            new[] { Crossroads, new Vector3(7f, 0f, 84f), Farm },
            new[] { Crossroads, new Vector3(40f, 0f, 67f), Bridge, Wagon },
            new[] { Crossroads, new Vector3(-24f, 0f, 66f), new Vector3(-50f, 0f, 72f), Camp },
        };

        /// <summary>Thin footpaths through the pines. Only the first three lead (the last one bends, so the house stays behind the ridge until the final steps) to the Miller place; the others go somewhere else.</summary>
        public static readonly Vector3[][] Paths =
        {
            new[] { Farm, new Vector3(5f, 0f, 127f), BurntTree },
            new[] { BurntTree, new Vector3(-5f, 0f, 155f), Well },
            new[] { Well, new Vector3(-30f, 0f, 176f), new Vector3(-37f, 0f, 190f), HouseDoor },
            new[] { BurntTree, new Vector3(36f, 0f, 164f), HunterBlind },
            new[] { Well, new Vector3(-18f, 0f, 167.4f) },                       // the few steps from the well to the graves
            new[] { new Vector3(5f, 0f, 127f), new Vector3(-28f, 0f, 134f), new Vector3(-58f, 0f, 124f), new Vector3(-64f, 0f, 96f), Camp },
        };

        /// <summary>Places Jack marks on his map once he has been there (story flag, position, is it the house).</summary>
        /// <summary>Hills that can be walked (or ridden) up: centre, radius and height in metres. Smooth domes, never steeper than about 27 degrees.</summary>
        public static readonly (Vector3 centre, float radius, float height)[] Hills =
        {
            (new Vector3(-52f, 0f, 36f), 22f, 8f),      // Lookout Hill, west of town: the whole valley can be read from the top
            (new Vector3(52f, 0f, 36f), 20f, 5.5f),
            (new Vector3(44f, 0f, 100f), 22f, 6f),
            (new Vector3(-30f, 0f, 96f), 20f, 5f),
        };
        public static Vector3 Lookout => Hills[0].centre + Vector3.up * Hills[0].height;
        /// <summary>Height of the ground above the plain at this point (0 everywhere except on a hill).</summary>
        public static float HillHeight(Vector3 p)
        {
            float best = 0f;
            foreach (var h in Hills)
            {
                float d = new Vector2(p.x - h.centre.x, p.z - h.centre.z).magnitude; if (d >= h.radius) continue;
                best = Mathf.Max(best, h.height * (0.5f + 0.5f * Mathf.Cos(Mathf.PI * d / h.radius)));
            }
            return best;
        }

        public static readonly (string flag, Vector3 at, bool house)[] MapMarks =
        {
            ("place_crossroads", Crossroads, false), ("place_farm", Farm, false), ("place_bridge", Bridge, false), ("found_wagon_m01", Wagon, false),
            ("trespassed_camp_m01", Camp, false), ("clue_camp", Camp, false), ("place_burnt_tree", BurntTree, false), ("place_well", Well, false),
            ("clue_graves", Graves, false), ("met_tobias", HunterBlind, false), ("saw_lookout", Hills[0].centre, false), ("saw_house_m01", House, true),
        };

        public const float ForestSouth = 120f;
        public const float RoadWidth = 5f, PathWidth = 1.5f;

        private static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
            float t = Mathf.Clamp01(Vector2.Dot(P - A, B - A) / Mathf.Max(0.0001f, (B - A).sqrMagnitude));
            return Vector2.Distance(P, A + (B - A) * t);
        }
        private static float Dist(Vector3 p, Vector3[][] lines)
        {
            float best = 9999f;
            foreach (var l in lines) for (int i = 0; i + 1 < l.Length; i++) best = Mathf.Min(best, SegDist(p, l[i], l[i + 1]));
            return best;
        }
        public static float RoadDistance(Vector3 p) => Dist(p, Roads);
        public static float PathDistance(Vector3 p) => Dist(p, Paths);
        public static bool InTown(Vector3 p) => Mathf.Abs(p.x) < 27f && p.z > -34f && p.z < 34f;
        public static bool InForest(Vector3 p) => p.z > ForestSouth && p.x < 150f;

        /// <summary>Where the map tells Jack to search. It starts as "somewhere in the northern forest" and tightens with every clue; it never sits exactly on the house.</summary>
        public static void SearchArea(int clues, out Vector3 centre, out float radius)
        {
            switch (Mathf.Clamp(clues, 0, 3))
            {
                case 0: centre = new Vector3(-5f, 0f, 162f); radius = 62f; break;
                case 1: centre = new Vector3(-22f, 0f, 168f); radius = 44f; break;
                case 2: centre = new Vector3(-40f, 0f, 178f); radius = 28f; break;
                default: centre = new Vector3(-52f, 0f, 186f); radius = 14f; break;
            }
        }
    }
}
