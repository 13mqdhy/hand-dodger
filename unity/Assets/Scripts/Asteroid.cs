using UnityEngine;

namespace HandDodger
{
    public enum AsteroidSize { Small, Medium, Large }
    public enum KillCause { Bullet, Shield, Nova, Cleared }

    /// <summary>Swept-sphere test between two moving points: did they come within `radius` during this frame?</summary>
    public static class Sweep
    {
        public static bool Hit(Vector3 aStart, Vector3 aEnd, Vector3 bStart, Vector3 bEnd, float radius)
        {
            Vector3 p0 = aStart - bStart;      // relative position at start of frame
            Vector3 p1 = aEnd - bEnd;          // relative position at end of frame
            Vector3 d = p1 - p0;
            float len2 = d.sqrMagnitude;
            float t = len2 > 1e-6f ? Mathf.Clamp01(-Vector3.Dot(p0, d) / len2) : 0f;
            Vector3 closest = p0 + d * t;
            return closest.sqrMagnitude <= radius * radius;
        }
    }

    /// <summary>A tumbling faceted rock with a glowing neon outline. Large rocks split into smaller ones when shot.</summary>
    public class Asteroid : MonoBehaviour
    {
        public AsteroidSize size;
        public float radius;          // visual radius
        public int hp;
        public Vector3 lateral;       // x/y drift (z is always the world scroll)
        public bool Dead;
        public float novaTimer = -1f; // >= 0: scheduled to be destroyed by a nova
        public Vector3 lastDelta;     // how far it moved last frame (for swept collision)

        public float HitRadius { get { return radius * 0.88f; } }
        /// <summary>How close a laser bolt must pass to count as a hit (a bit generous, so shooting feels fair).</summary>
        public float BoltRadius { get { return radius * 1.05f + 0.45f; } }
        public Color HazardColor { get { return ColorFor(size); } }

        static Mesh[] meshes;
        static Material[] rockMats = new Material[3];
        static Material[] shellMats = new Material[3];

        Transform visual;
        Transform shell;
        MeshRenderer shellRenderer;
        MaterialPropertyBlock mpb;
        Vector3 tumbleAxis;
        float tumbleSpeed;
        float flash;
        float baseScale;
        float lastFade;
        const float OutlineIntensity = 1.9f;

        public static Color ColorFor(AsteroidSize s)
        {
            switch (s)
            {
                case AsteroidSize.Large: return Palette.Violet;
                case AsteroidSize.Medium: return Palette.Magenta;
                default: return Palette.Ember;
            }
        }

        public static float RadiusFor(AsteroidSize s)
        {
            switch (s)
            {
                case AsteroidSize.Large: return 2.1f;
                case AsteroidSize.Medium: return 1.25f;
                default: return 0.7f;
            }
        }

        public static int HpFor(AsteroidSize s)
        {
            switch (s)
            {
                case AsteroidSize.Large: return 2;
                case AsteroidSize.Medium: return 1;
                default: return 1;
            }
        }

        static void Prepare()
        {
            if (meshes != null && meshes[0] != null) return;
            meshes = new Mesh[6];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = MeshFactory.BuildAsteroid(11 + i * 7, 2);
            for (int i = 0; i < 3; i++)
            {
                Color hazard = ColorFor((AsteroidSize)i);
                Color rock = Color.Lerp(Palette.HullDark, hazard, 0.30f);
                rockMats[i] = GameMaterials.Lit(rock, 0.15f, 0.30f, Color.black);
                shellMats[i] = GameMaterials.Fresnel(hazard, 2.4f, OutlineIntensity, 0.0f, 0f);
            }
        }

        public void Init(AsteroidSize s, int seed)
        {
            Prepare();
            size = s;
            radius = RadiusFor(s);
            hp = HpFor(s);
            Dead = false;
            novaTimer = -1f;

            System.Random rng = new System.Random(seed);
            Mesh mesh = meshes[rng.Next(meshes.Length)];
            baseScale = radius;

            GameObject v = new GameObject("Rock");
            v.transform.SetParent(transform, false);
            v.transform.localScale = Vector3.one * baseScale;
            v.transform.localRotation = Random.rotation;
            v.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = v.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rockMats[(int)s];
            visual = v.transform;

            GameObject sh = new GameObject("Outline");
            sh.transform.SetParent(v.transform, false);
            sh.transform.localScale = Vector3.one * 1.045f;
            sh.AddComponent<MeshFilter>().sharedMesh = mesh;
            shellRenderer = sh.AddComponent<MeshRenderer>();
            shellRenderer.sharedMaterial = shellMats[(int)s];
            shellRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shellRenderer.receiveShadows = false;
            shell = sh.transform;

            mpb = new MaterialPropertyBlock();
            tumbleAxis = Random.onUnitSphere;
            tumbleSpeed = Random.Range(18f, 70f) / Mathf.Sqrt(radius);
        }

        public void Hit()
        {
            flash = 1f;
        }

        public void Tick(float dt, float worldSpeed)
        {
            Vector3 before = transform.position;
            transform.position = before + new Vector3(lateral.x, lateral.y, -worldSpeed) * dt;
            lastDelta = transform.position - before;
            visual.Rotate(tumbleAxis, tumbleSpeed * dt, Space.Self);

            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - dt * 5f);
                visual.localScale = Vector3.one * baseScale * (1f + 0.12f * flash);
            }

            // the neon outline fades in over the first 45 units so rocks don't pop into view
            float fade = Mathf.Clamp01((AsteroidField.SpawnZ - transform.position.z) / 45f);
            if (flash > 0f || fade < 1f || lastFade < 1f)
            {
                shellRenderer.GetPropertyBlock(mpb);
                mpb.SetFloat("_Flash", flash);
                mpb.SetFloat("_Intensity", OutlineIntensity * fade);
                shellRenderer.SetPropertyBlock(mpb);
            }
            lastFade = fade;
        }
    }

    /// <summary>A spinning gold crystal. Fly into it for points and charge.</summary>
    public class EnergyCore : MonoBehaviour
    {
        public const float PickupRadius = 1.9f;
        public Vector3 lastDelta;
        Transform crystal;
        static Mesh mesh;
        static Material mat, haloMat;
        float phase;

        public void Init()
        {
            if (mesh == null) mesh = MeshFactory.BuildCrystal();
            if (mat == null) mat = GameMaterials.Emissive(Palette.Gold, 3.2f);
            if (haloMat == null) haloMat = GameMaterials.Glow(Palette.Gold, 1.6f, 1.4f);

            GameObject c = new GameObject("Crystal");
            c.transform.SetParent(transform, false);
            c.transform.localScale = Vector3.one * 0.8f;
            c.AddComponent<MeshFilter>().sharedMesh = mesh;
            c.AddComponent<MeshRenderer>().sharedMaterial = mat;
            crystal = c.transform;

            GameObject h = new GameObject("Halo");
            h.transform.SetParent(transform, false);
            h.transform.localScale = Vector3.one * 5.5f;
            h.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad();
            MeshRenderer hr = h.AddComponent<MeshRenderer>();
            hr.sharedMaterial = haloMat;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            phase = Random.value * 6.28f;
        }

        public void Tick(float dt, float worldSpeed)
        {
            Vector3 before = transform.position;
            transform.position = before + new Vector3(0f, 0f, -worldSpeed) * dt;
            lastDelta = transform.position - before;
            crystal.Rotate(0f, 140f * dt, 0f, Space.World);
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 6f + phase);
            crystal.localScale = Vector3.one * 0.8f * pulse;
        }
    }
}
