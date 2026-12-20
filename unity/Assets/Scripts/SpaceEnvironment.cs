using UnityEngine;
using UnityEngine.Rendering;

namespace HandDodger
{
    /// <summary>Lights, fog, flowing stars, nebula clouds and a gas giant: everything that is "just scenery".</summary>
    public class SpaceEnvironment : MonoBehaviour
    {
        ParticleSystem stars;
        ParticleSystem dust;
        Transform planet;
        Transform moon;

        public void Build()
        {
            BuildLighting();
            BuildStars();
            BuildNebulae();
            BuildPlanet();
        }

        void BuildLighting()
        {
            // key light: from upper-left behind the camera, so the faces you see are lit
            GameObject keyGo = new GameObject("KeyLight");
            keyGo.transform.SetParent(transform, false);
            keyGo.transform.rotation = Quaternion.Euler(40f, 35f, 0f);
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = Palette.KeyLight;
            key.intensity = 1.35f;
            key.shadows = LightShadows.None;

            // magenta rim light from ahead, for edge definition
            GameObject rimGo = new GameObject("RimLight");
            rimGo.transform.SetParent(transform, false);
            rimGo.transform.rotation = Quaternion.Euler(20f, 200f, 0f);
            Light rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Palette.Magenta;
            rim.intensity = 0.85f;
            rim.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("2A3A7A");
            RenderSettings.ambientEquatorColor = Palette.Hex("1A2250");
            RenderSettings.ambientGroundColor = Palette.Hex("0A0C20");
            RenderSettings.skybox = null;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Void;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 150f;
        }

        void BuildStars()
        {
            // distant stars drift towards the camera and fade out before they get big and fuzzy
            stars = MakeStarSystem("Stars", new Vector3(0f, 0f, 420f), 60f, 330f, new Vector3(950f, 600f, 1f),
                0.9f, 2.6f, 420f, 0.95f, false);

            // fast, faint streaks near the camera: they sell the feeling of speed
            dust = MakeStarSystem("SpeedDust", new Vector3(0f, 0f, 110f), 95f, 130f, new Vector3(40f, 26f, 1f),
                0.10f, 0.30f, 85f, 0.7f, true);
        }

        ParticleSystem MakeStarSystem(string name, Vector3 position, float speed, float travel, Vector3 box,
            float minSize, float maxSize, float rate, float alpha, bool stretch)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;                      // set BEFORE the system starts (it pre-warms in world space)
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // box shape emits along +Z, we want towards the camera
            go.SetActive(false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            Color blue = Palette.Hex("9CC8FF");
            Color pink = Palette.Hex("FFB8E0");

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = travel / speed;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(blue.r, blue.g, blue.b, alpha), new Color(pink.r, pink.g, pink.b, alpha));

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.10f), new GradientAlphaKey(1f, 0.70f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GameMaterials.Glow(Color.white, 1.8f, 3.0f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.05f;
                r.lengthScale = 2.5f;
            }
            else
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
            }

            go.SetActive(true);
            return ps;
        }

        void BuildNebulae()
        {
            // big soft additive clouds, far behind everything else
            Cloud(new Vector3(-260f, 90f, 1250f), 900f, Palette.Violet, 0.55f);
            Cloud(new Vector3(300f, -40f, 1350f), 1100f, Palette.Magenta, 0.40f);
            Cloud(new Vector3(40f, 160f, 1500f), 1300f, Palette.Cyan, 0.28f);
            Cloud(new Vector3(-80f, -200f, 1100f), 700f, Palette.Hex("3A5BFF"), 0.40f);
        }

        void Cloud(Vector3 pos, float size, Color color, float intensity)
        {
            GameObject go = new GameObject("Nebula");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size, size * 0.7f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GameMaterials.Glow(color, intensity, 1.1f);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        void BuildPlanet()
        {
            Vector3 lightDir = new Vector3(0.55f, -0.25f, 0.8f); // sun is up-left of the camera view
            GameObject p = new GameObject("Planet");
            p.transform.SetParent(transform, false);
            p.transform.position = new Vector3(-360f, -130f, 950f);
            p.transform.localScale = Vector3.one * 520f;
            p.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere();
            MeshRenderer pr = p.AddComponent<MeshRenderer>();
            pr.sharedMaterial = GameMaterials.Planet(Palette.Violet, Palette.Hex("120C3A"), Palette.Magenta, lightDir);
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            planet = p.transform;

            GameObject atm = new GameObject("Atmosphere");
            atm.transform.SetParent(p.transform, false);
            atm.transform.localScale = Vector3.one * 1.07f;
            atm.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere();
            MeshRenderer ar = atm.AddComponent<MeshRenderer>();
            ar.sharedMaterial = GameMaterials.Fresnel(Palette.Magenta, 3.5f, 1.4f, 0f, 0f);
            ar.shadowCastingMode = ShadowCastingMode.Off;
            ar.receiveShadows = false;

            GameObject m = new GameObject("Moon");
            m.transform.SetParent(transform, false);
            m.transform.position = new Vector3(260f, 120f, 820f);
            m.transform.localScale = Vector3.one * 70f;
            m.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere();
            MeshRenderer mr = m.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GameMaterials.Planet(Palette.Cyan, Palette.Hex("0A1530"), Palette.Cyan, lightDir);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            moon = m.transform;
        }

        /// <summary>Called every frame so the stars speed up as the game does.</summary>
        public void SetSpeed(float worldSpeed)
        {
            float k = worldSpeed / 28f;
            if (stars != null) { ParticleSystem.MainModule m = stars.main; m.simulationSpeed = k; }
            if (dust != null) { ParticleSystem.MainModule m = dust.main; m.simulationSpeed = k; }
        }

        void Update()
        {
            if (planet != null) planet.Rotate(0f, 0.6f * Time.deltaTime, 0f, Space.Self);
            if (moon != null) moon.Rotate(0f, 2.5f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
