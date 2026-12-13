using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDraw.Editor
{
    /// <summary>What makes the street a place where people live: a card table, the smith's yard, notices on the sheriff's wall, benches, a flock of birds.</summary>
    public static partial class Environment
    {
        public static ParticleSystem Birds;

        static void Poster(Transform parent, Vector3 pos, float yaw, string text, float w = 0.55f, float h = 0.75f)
        {
            var paper = WesternAssets.Lit("Town_Paper", null, null, new Color(0.86f, 0.80f, 0.64f), 0.03f, 0f);
            var p = Box("Poster", parent, pos, new Vector3(w, h, 0.02f), paper, false); p.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (font == null) return;
            var tg = new GameObject("PosterText"); tg.transform.SetParent(p.transform, false);
            tg.transform.localPosition = new Vector3(0, 0, -0.6f); tg.transform.localScale = new Vector3(1f / w, 1f / h, 1f / 0.02f);
            var t = tg.AddComponent<TextMeshPro>(); t.font = font; t.text = text; t.fontSize = 0.7f; t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.14f, 0.10f, 0.08f); t.rectTransform.sizeDelta = new Vector2(w * 0.92f, h * 0.92f); t.enableWordWrapping = true; t.fontStyle = FontStyles.Bold;
        }

        static void TownLife()
        {
            var wood = WesternAssets.Lit("Trim_A", PlankTex(), null, new Color(0.55f, 0.42f, 0.32f), 0.05f, 0f, new Vector2(2f, 1f));
            var iron = WesternAssets.Lit("Town_Iron", null, null, new Color(0.16f, 0.16f, 0.17f), 0.35f, 0.6f);
            var card = WesternAssets.Lit("Town_Card", null, null, new Color(0.93f, 0.91f, 0.85f), 0.1f, 0f);

            // saloon porch: the card table
            var poker = Group("Saloon_CardTable", new Vector3(-12.25f, 0.24f, -12.45f));
            Cyl("Top", poker, new Vector3(0, 0.72f, 0), new Vector3(1.0f, 0.03f, 1.0f), wood, false);
            Box("Leg", poker, new Vector3(0, 0.36f, 0), new Vector3(0.12f, 0.72f, 0.12f), wood);
            for (int i = 0; i < 5; i++) Box("Card", poker, new Vector3(-0.2f + i * 0.09f, 0.756f, 0.12f - (i % 2) * 0.05f), new Vector3(0.06f, 0.004f, 0.09f), card, false).transform.localRotation = Quaternion.Euler(0f, i * 17f, 0f);
            Cyl("Bottle", poker, new Vector3(0.3f, 0.86f, -0.2f), new Vector3(0.07f, 0.12f, 0.07f), WesternAssets.Lit("Town_Glass", null, null, new Color(0.2f, 0.3f, 0.16f), 0.8f, 0f), false);
            Box("Stool", poker, new Vector3(0f, 0.22f, 0.95f), new Vector3(0.4f, 0.44f, 0.4f), wood, false);
            Box("Stool", poker, new Vector3(0f, 0.22f, -0.95f), new Vector3(0.4f, 0.44f, 0.4f), wood, false);
            Box("Bench", Group("Church_Bench", new Vector3(-6.5f, 0.24f, 19.3f)), new Vector3(0, 0.22f, 0), new Vector3(1.6f, 0.44f, 0.45f), wood, false);

            // sheriff's office: Hale is in there with a bottle; the wall says what he signed
            var sh = Group("Sheriff_Wall", new Vector3(-13.46f, 0.24f, -1f), 90f);
            Poster(sh, new Vector3(-2.2f, 1.55f, 0f), 180f, "WANTED\n\nfor asking\nquestions\n\n$50");
            Poster(sh, new Vector3(-1.5f, 1.5f, 0f), 184f, "INQUEST 1872\n\nMiller ranch\nfire\n\nACCIDENT\n\nT. Hale", 0.6f, 0.8f);
            Poster(sh, new Vector3(2.1f, 1.6f, 0f), 177f, "DUST CREEK &\nWESTERN RLY\n\nwater survey\n\nV. KANE\nagent", 0.5f, 0.7f);

            // the smith's yard beside the stable
            var smith = Group("Smithy", new Vector3(15.5f, 0f, 17.5f), -90f);
            Box("AnvilBlock", smith, new Vector3(0, 0.3f, 1.2f), new Vector3(0.5f, 0.6f, 0.5f), wood);
            Box("Anvil", smith, new Vector3(0, 0.72f, 1.2f), new Vector3(0.28f, 0.24f, 0.7f), iron, false);
            Box("AnvilHorn", smith, new Vector3(0, 0.78f, 1.65f), new Vector3(0.14f, 0.1f, 0.3f), iron, false);
            Box("Forge", smith, new Vector3(1.6f, 0.45f, 0f), new Vector3(1.3f, 0.9f, 1.3f), WesternAssets.Lit("Wild_Stone", SandTex(), null, new Color(0.58f, 0.57f, 0.55f), 0.05f, 0f, new Vector2(2f, 2f)));
            var coals = new GameObject("ForgeFire").transform; coals.SetParent(smith, false); coals.localPosition = new Vector3(1.6f, 0.95f, 0f); Fire(coals);
            Box("RoofPostA", smith, new Vector3(2.6f, 1.4f, -1.2f), new Vector3(0.16f, 2.8f, 0.16f), wood);
            Box("RoofPostB", smith, new Vector3(2.6f, 1.4f, 2.2f), new Vector3(0.16f, 2.8f, 0.16f), wood);
            Box("RoofPostC", smith, new Vector3(-1.2f, 1.4f, -1.2f), new Vector3(0.16f, 2.8f, 0.16f), wood);
            Box("RoofPostD", smith, new Vector3(-1.2f, 1.4f, 2.2f), new Vector3(0.16f, 2.8f, 0.16f), wood);
            Box("Roof", smith, new Vector3(0.7f, 2.85f, 0.5f), new Vector3(4.4f, 0.1f, 4.0f), wood, false);
            for (int i = 0; i < 4; i++) Cyl("Horseshoe", smith, new Vector3(-0.9f + i * 0.16f, 0.03f, 2.6f), new Vector3(0.2f, 0.012f, 0.2f), iron, false);
            Prop("wooden_bucket_01", new Vector3(14.2f, 0f, 19.4f), 20f, 1f);
            Prop("wooden_barrels_01", new Vector3(17.6f, 0f, 19.8f), 60f, 1f);

            // birds that go up from the trees when a shot rolls down the valley
            var bg = new GameObject("Birds_Crossroads"); bg.transform.SetParent(root, false); bg.transform.position = WorldLayout.Crossroads + new Vector3(-26f, 7f, 30f);
            var ps = bg.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.duration = 1f; main.startLifetime = 7f; main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f); main.maxParticles = 30; main.startColor = new Color(0.08f, 0.07f, 0.07f, 1f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            var shp = ps.shape; shp.shapeType = ParticleSystemShapeType.Cone; shp.angle = 35f; shp.radius = 6f; shp.rotation = new Vector3(-60f, 30f, 0f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 1.2f; noise.frequency = 0.6f;
            var r = bg.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = WesternAssets.Particle("VFX_Birds", WesternAssets.SoftCircle(), false); r.shadowCastingMode = ShadowCastingMode.Off;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.2f; r.velocityScale = 0.02f;
            Birds = ps;
        }
    }
}
