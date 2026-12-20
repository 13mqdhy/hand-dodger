using UnityEngine;

namespace HandDodger
{
    /// <summary>
    /// All one-shot visual effects: explosions, sparks, pickups, shockwave rings.
    /// One shared particle system is reused for everything (nothing is created per event).
    /// </summary>
    public class Fx : MonoBehaviour
    {
        public static Fx I;

        ParticleSystem glow;

        class Wave
        {
            public Transform t;
            public Material mat;
            public float age, dur, maxRadius;
            public Color color;
            public bool active;
        }

        Wave[] waves;
        int nextWave;

        void Awake()
        {
            I = this;
            BuildParticles();
            BuildWaves();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void BuildParticles()
        {
            GameObject go = new GameObject("FxGlowParticles");
            go.transform.SetParent(transform, false);
            go.SetActive(false); // configure first, so nothing plays by accident
            glow = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = glow.main;
            main.loop = true;          // stays 'playing' forever; emission is off, we only ever Emit() by hand
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule em = glow.emission;
            em.enabled = false;
            ParticleSystem.ShapeModule shape = glow.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule sol = glow.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve shrink = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.85f), new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, shrink);

            ParticleSystem.ColorOverLifetimeModule col = glow.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystem.LimitVelocityOverLifetimeModule drag = glow.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0f;
            drag.dampen = 0.06f;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = GameMaterials.Glow(Color.white, 2.4f, 1.6f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            go.SetActive(true);
        }

        void BuildWaves()
        {
            waves = new Wave[6];
            for (int i = 0; i < waves.Length; i++)
            {
                GameObject go = new GameObject("Shockwave" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Wave w = new Wave();
                w.t = go.transform;
                w.mat = GameMaterials.Fresnel(Palette.Cyan, 2.2f, 2.5f, 0f, 0f);
                mr.sharedMaterial = w.mat;
                go.SetActive(false);
                waves[i] = w;
            }
        }

        // ------------------------------------------------------------------ public effects
        /// <summary>Spray of glowing particles flying outwards in all directions.</summary>
        public void Burst(Vector3 pos, Color color, int count, float speed, float size, float life)
        {
            if (glow == null) return;
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.applyShapeToPosition = false;
            ep.position = pos;
            ep.startColor = color;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                ep.velocity = dir * speed * Random.Range(0.25f, 1f);
                ep.startLifetime = life * Random.Range(0.55f, 1.1f);
                ep.startSize = size * Random.Range(0.5f, 1.25f);
                glow.Emit(ep, 1);
            }
        }

        /// <summary>A single big soft flash (the "pop" at the heart of an explosion).</summary>
        public void Flash(Vector3 pos, Color color, float size, float life = 0.25f)
        {
            if (glow == null) return;
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.applyShapeToPosition = false;
            ep.position = pos;
            ep.velocity = Vector3.zero;
            ep.startColor = color;
            ep.startSize = size;
            ep.startLifetime = life;
            glow.Emit(ep, 1);
        }

        public void Explosion(Vector3 pos, Color color, float scale)
        {
            Flash(pos, Palette.White, 3.2f * scale, 0.18f);
            Flash(pos, color, 5.5f * scale, 0.35f);
            Burst(pos, color, Mathf.RoundToInt(26 * scale), 13f * scale, 0.55f * scale, 0.9f);
            Burst(pos, Palette.White, Mathf.RoundToInt(8 * scale), 18f * scale, 0.25f * scale, 0.55f);
        }

        public void Sparks(Vector3 pos, Color color, int count)
        {
            Flash(pos, color, 1.2f, 0.12f);
            Burst(pos, color, count, 9f, 0.22f, 0.4f);
        }

        public void Pickup(Vector3 pos)
        {
            Flash(pos, Palette.Gold, 4.5f, 0.3f);
            Burst(pos, Palette.Gold, 28, 8f, 0.35f, 0.8f);
            Shockwave(pos, Palette.Gold, 3.2f, 0.4f);
        }

        /// <summary>An expanding glowing ring/sphere.</summary>
        public void Shockwave(Vector3 pos, Color color, float maxRadius, float duration)
        {
            Wave w = waves[nextWave];
            nextWave = (nextWave + 1) % waves.Length;
            w.t.position = pos;
            w.t.localScale = Vector3.one * 0.1f;
            w.color = color;
            w.maxRadius = maxRadius;
            w.dur = duration;
            w.age = 0f;
            w.active = true;
            w.t.gameObject.SetActive(true);
            w.mat.SetColor("_Color", color);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < waves.Length; i++)
            {
                Wave w = waves[i];
                if (!w.active) continue;
                w.age += dt;
                float k = Mathf.Clamp01(w.age / w.dur);
                float eased = 1f - (1f - k) * (1f - k) * (1f - k); // out-cubic
                w.t.localScale = Vector3.one * Mathf.Max(0.1f, w.maxRadius * 2f * eased);
                w.mat.SetFloat("_Intensity", Mathf.Lerp(3f, 0f, k * k));
                if (k >= 1f)
                {
                    w.active = false;
                    w.t.gameObject.SetActive(false);
                }
            }
        }
    }
}
