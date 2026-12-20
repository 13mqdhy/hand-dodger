using UnityEngine;

namespace HandDodger
{
    /// <summary>The player's fighter: model, movement, cannons, shield and nova charge.</summary>
    public class PlayerShip : MonoBehaviour
    {
        public static readonly Vector2 Bounds = new Vector2(8.2f, 4.4f);
        public const float HitRadius = 0.8f;
        public const float ShieldRadius = 2.35f;

        public bool Alive { get; private set; }
        public float Invuln;
        public Vector3 PrevPosition { get; private set; }
        public Vector3 Velocity { get; private set; }

        public float ShieldEnergy { get; private set; }
        public bool ShieldActive { get; private set; }
        public bool ShieldLocked { get; private set; }
        public float NovaCharge;
        public bool NovaReady { get { return NovaCharge >= 100f; } }

        BulletSystem bullets;
        Transform visual;
        Transform shieldT;
        Material shieldMat;
        Light cannonLight;
        MeshRenderer[] renderers;
        ParticleSystem[] exhausts;

        Vector3 target;
        Quaternion visualRot = Quaternion.identity;
        float fireCooldown;
        bool leftCannon;
        float shieldVis;
        float shieldFlash;
        float idleTime;
        bool wasShielding;

        // ------------------------------------------------------------------ build
        public void Build(BulletSystem b)
        {
            bullets = b;
            MeshFactory.ShipParts parts = MeshFactory.BuildShip();

            GameObject v = new GameObject("ShipVisual");
            v.transform.SetParent(transform, false);
            visual = v.transform;

            Material hullDark = GameMaterials.Lit(Palette.HullDark, 0.65f, 0.55f, Color.black);
            Material hullLight = GameMaterials.Lit(Palette.Hull, 0.55f, 0.60f, Color.black);
            Material glowCyan = GameMaterials.Emissive(Palette.Cyan, 3.2f);
            Material glowMagenta = GameMaterials.Emissive(Palette.Magenta, 3.2f);
            Material glass = GameMaterials.Lit(new Color(0.02f, 0.05f, 0.1f), 0.9f, 0.95f, Palette.Cyan * 0.9f);

            System.Collections.Generic.List<MeshRenderer> rs = new System.Collections.Generic.List<MeshRenderer>();
            rs.Add(AddPart(v.transform, "HullDark", parts.hullDark, hullDark));
            rs.Add(AddPart(v.transform, "HullLight", parts.hullLight, hullLight));
            rs.Add(AddPart(v.transform, "GlowCyan", parts.glowCyan, glowCyan));
            rs.Add(AddPart(v.transform, "GlowMagenta", parts.glowMagenta, glowMagenta));
            rs.Add(AddPart(v.transform, "Cockpit", parts.cockpit, glass));
            renderers = rs.ToArray();

            // engine glow halos + exhaust flames
            Material halo = GameMaterials.Glow(Palette.Cyan, 2.2f, 1.5f);
            exhausts = new ParticleSystem[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.95f : 0.95f;
                GameObject h = new GameObject("EngineHalo");
                h.transform.SetParent(v.transform, false);
                h.transform.localPosition = new Vector3(x, -0.08f, -1.9f);
                h.transform.localScale = Vector3.one * 1.5f;
                h.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad();
                MeshRenderer hr = h.AddComponent<MeshRenderer>();
                hr.sharedMaterial = halo;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                exhausts[i] = BuildExhaust(v.transform, new Vector3(x, -0.08f, -1.75f));
            }

            // shield bubble
            GameObject s = new GameObject("Shield");
            s.transform.SetParent(transform, false);
            s.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere();
            MeshRenderer sr = s.AddComponent<MeshRenderer>();
            shieldMat = GameMaterials.Fresnel(Palette.Cyan, 2.4f, 2.4f, 0.05f, 0.35f);
            sr.sharedMaterial = shieldMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            shieldT = s.transform;
            s.SetActive(false);

            // a cyan light travelling with the ship tints nearby rocks
            GameObject l = new GameObject("ShipLight");
            l.transform.SetParent(transform, false);
            l.transform.localPosition = new Vector3(0f, 0.6f, 2.5f);
            cannonLight = l.AddComponent<Light>();
            cannonLight.type = LightType.Point;
            cannonLight.color = Palette.Cyan;
            cannonLight.range = 12f;
            cannonLight.intensity = 2.0f;
            cannonLight.shadows = LightShadows.None;

            Respawn(true);
        }

        static MeshRenderer AddPart(Transform parent, string name, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }

        ParticleSystem BuildExhaust(Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject("Exhaust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // shape emits along local +Z, we want backwards
            go.SetActive(false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 85f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 3f;
            shape.radius = 0.06f;

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.05f));

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Palette.White, 0f),
                    new GradientColorKey(Palette.Cyan, 0.35f),
                    new GradientColorKey(Palette.Violet, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.7f, 0.5f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = GameMaterials.Glow(Color.white, 2.0f, 1.4f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            go.SetActive(true);
            return ps;
        }

        // ------------------------------------------------------------------ state
        public void Respawn(bool fullReset)
        {
            Alive = true;
            Invuln = fullReset ? 0f : 2.4f;
            target = Vector3.zero;
            transform.position = Vector3.zero;
            PrevPosition = Vector3.zero;
            Velocity = Vector3.zero;
            visualRot = Quaternion.identity;
            if (fullReset)
            {
                ShieldEnergy = 100f;
                NovaCharge = 0f;
                ShieldLocked = false;
            }
            ShieldActive = false;
            shieldVis = 0f;
            if (shieldT != null) shieldT.gameObject.SetActive(false);
            SetVisible(true);
            foreach (ParticleSystem ps in exhausts) { var e = ps.emission; e.enabled = true; }
        }

        public void Explode()
        {
            Alive = false;
            ShieldActive = false;
            SetVisible(false);
            foreach (ParticleSystem ps in exhausts) { var e = ps.emission; e.enabled = false; }
            if (shieldT != null) shieldT.gameObject.SetActive(false);
            cannonLight.intensity = 0f;
        }

        void SetVisible(bool on)
        {
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = on;
            visual.gameObject.SetActive(on);
            cannonLight.enabled = on;
        }

        /// <summary>The shield took a hit (rock smashed into it).</summary>
        public void AbsorbImpact(float energyCost, Vector3 where)
        {
            ShieldEnergy = Mathf.Max(0f, ShieldEnergy - energyCost);
            shieldFlash = 1f;
            GameManager.I.OnShieldImpact(where);
            if (ShieldEnergy <= 0.01f) BreakShield();
        }

        void BreakShield()
        {
            ShieldLocked = true;
            ShieldActive = false;
            Fx.I.Burst(transform.position, Palette.Cyan, 40, 14f, 0.5f, 0.7f);
            Fx.I.Shockwave(transform.position, Palette.Cyan, 5f, 0.35f);
            GameManager.I.Audio.Play(Sfx.ShieldBreak);
            GameManager.I.Cam.AddTrauma(0.5f);
        }

        public void AddNova(float amount)
        {
            bool wasReady = NovaReady;
            NovaCharge = Mathf.Min(100f, NovaCharge + amount);
            if (!wasReady && NovaReady) GameManager.I.OnNovaReady();
        }

        public void AddShield(float amount)
        {
            ShieldEnergy = Mathf.Min(100f, ShieldEnergy + amount);
        }

        // ------------------------------------------------------------------ per frame
        public void Tick(float dt, PlayerInput input, bool controllable)
        {
            PrevPosition = transform.position;
            idleTime += dt;
            Vector3 pos = transform.position;

            if (Alive)
            {
                if (controllable)
                {
                    if (input.UsingHand)
                    {
                        target = new Vector3((input.Aim01.x - 0.5f) * 2f * Bounds.x, (input.Aim01.y - 0.5f) * 2f * Bounds.y, 0f);
                    }
                    else
                    {
                        target += new Vector3(input.MoveAxis.x, input.MoveAxis.y, 0f) * 15f * dt;
                    }
                }
                else
                {
                    // title screen: hover gently
                    target = new Vector3(Mathf.Sin(idleTime * 0.6f) * 2.2f, Mathf.Sin(idleTime * 0.9f) * 0.8f, 0f);
                }
                target.x = Mathf.Clamp(target.x, -Bounds.x, Bounds.x);
                target.y = Mathf.Clamp(target.y, -Bounds.y, Bounds.y);

                float k = 1f - Mathf.Exp(-13f * dt);
                Vector3 newPos = Vector3.Lerp(pos, target, k);
                Velocity = dt > 0f ? (newPos - pos) / dt : Vector3.zero;
                pos = newPos;
                transform.position = pos;

                // bank into the turn
                float roll = Mathf.Clamp(-Velocity.x * 2.6f, -55f, 55f);
                float pitch = Mathf.Clamp(-Velocity.y * 2.2f, -28f, 28f);
                float yaw = Mathf.Clamp(Velocity.x * 1.1f, -18f, 18f);
                Quaternion wanted = Quaternion.Euler(pitch, yaw, roll);
                visualRot = Quaternion.Slerp(visualRot, wanted, 1f - Mathf.Exp(-9f * dt));
                visual.localRotation = visualRot;
                visual.localPosition = new Vector3(0f, Mathf.Sin(idleTime * 2.2f) * 0.06f, 0f);

                TickWeapons(dt, input, controllable);
                TickShield(dt, input, controllable);
                TickNova(input, controllable);

                if (Invuln > 0f)
                {
                    Invuln -= dt;
                    bool show = Invuln <= 0f || Mathf.Repeat(Invuln * 11f, 1f) > 0.45f;
                    for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = show;
                }
                else if (!renderers[0].enabled)
                {
                    for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = true;
                }
            }

            TickShieldVisual(dt);
            cannonLight.intensity = Mathf.Lerp(cannonLight.intensity, Alive ? (fireCooldown > 0.06f ? 3.2f : 2.0f) : 0f, 1f - Mathf.Exp(-18f * dt));
        }

        void TickWeapons(float dt, PlayerInput input, bool controllable)
        {
            fireCooldown -= dt;
            if (!controllable || !input.Fire || fireCooldown > 0f) return;
            fireCooldown = 0.105f;
            leftCannon = !leftCannon;
            float side = leftCannon ? -1f : 1f;
            Vector3 muzzle = transform.position + new Vector3(side * 1.05f, -0.1f, 1.0f);
            bullets.Fire(muzzle);
            Fx.I.Flash(muzzle + new Vector3(0f, 0f, 0.4f), Palette.Cyan, 0.9f, 0.08f);
            GameManager.I.Audio.Play(Sfx.Laser);
        }

        void TickShield(float dt, PlayerInput input, bool controllable)
        {
            bool wants = controllable && input.Shield;
            if (ShieldLocked && ShieldEnergy >= 30f) ShieldLocked = false;

            bool active = wants && !ShieldLocked && ShieldEnergy > 0.5f;
            if (active)
            {
                ShieldEnergy = Mathf.Max(0f, ShieldEnergy - 24f * dt);
                if (ShieldEnergy <= 0.01f)
                {
                    BreakShield();
                    active = false;
                }
            }
            else if (!wants)
            {
                ShieldEnergy = Mathf.Min(100f, ShieldEnergy + 15f * dt);
            }

            if (active && !wasShielding) GameManager.I.Audio.Play(Sfx.ShieldOn);
            wasShielding = active;
            ShieldActive = active;
        }

        void TickNova(PlayerInput input, bool controllable)
        {
            if (!controllable || !input.NovaPressed || !NovaReady) return;
            NovaCharge = 0f;
            GameManager.I.TriggerNova(transform.position);
        }

        void TickShieldVisual(float dt)
        {
            float goal = ShieldActive ? 1f : 0f;
            shieldVis = Mathf.MoveTowards(shieldVis, goal, dt * (ShieldActive ? 6f : 4f));
            shieldFlash = Mathf.MoveTowards(shieldFlash, 0f, dt * 4f);

            if (shieldVis <= 0.01f)
            {
                if (shieldT.gameObject.activeSelf) shieldT.gameObject.SetActive(false);
                return;
            }
            if (!shieldT.gameObject.activeSelf) shieldT.gameObject.SetActive(true);

            float wobble = 1f + 0.015f * Mathf.Sin(Time.time * 24f);
            shieldT.localScale = Vector3.one * (ShieldRadius * 2f * (0.8f + 0.2f * shieldVis) * wobble);
            shieldT.localRotation = Quaternion.Euler(0f, Time.time * 20f, 0f);
            float low = ShieldEnergy < 25f ? (0.6f + 0.4f * Mathf.Sin(Time.time * 18f)) : 1f; // flickers when nearly empty
            shieldMat.SetFloat("_Intensity", 2.4f * shieldVis * low);
            shieldMat.SetFloat("_Flash", shieldFlash);
        }
    }
}
