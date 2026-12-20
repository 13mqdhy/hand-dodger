using UnityEngine;

namespace HandDodger
{
    /// <summary>A fixed pool of glowing laser bolts. Nothing is created or destroyed while playing.</summary>
    public class BulletSystem : MonoBehaviour
    {
        const int PoolSize = 64;
        const float Speed = 135f;
        const float Lifetime = 1.4f;

        class Bolt
        {
            public Transform t;
            public bool active;
            public float life;
        }

        Bolt[] pool;
        AsteroidField field;

        public void Init(AsteroidField f)
        {
            field = f;
            Mesh mesh = MeshFactory.BuildBolt();
            Material core = GameMaterials.Fresnel(Palette.White, 0f, 3.5f, 0f, 0f);
            Material halo = GameMaterials.Glow(Palette.Cyan, 2.4f, 1.3f);

            pool = new Bolt[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go = new GameObject("Bolt");
                go.transform.SetParent(transform, false);

                GameObject c = new GameObject("Core");
                c.transform.SetParent(go.transform, false);
                c.transform.localScale = new Vector3(1f, 1f, 1.5f);
                c.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer cr = c.AddComponent<MeshRenderer>();
                cr.sharedMaterial = core;
                cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                GameObject h = new GameObject("Halo");
                h.transform.SetParent(go.transform, false);
                h.transform.localScale = Vector3.one * 1.7f;
                h.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad();
                MeshRenderer hr = h.AddComponent<MeshRenderer>();
                hr.sharedMaterial = halo;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                go.SetActive(false);
                pool[i] = new Bolt { t = go.transform };
            }
        }

        public void Fire(Vector3 position)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i].active) continue;
                pool[i].active = true;
                pool[i].life = Lifetime;
                pool[i].t.position = position;
                pool[i].t.gameObject.SetActive(true);
                return;
            }
        }

        public void ClearAll()
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i].active = false;
                pool[i].t.gameObject.SetActive(false);
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                Bolt b = pool[i];
                if (!b.active) continue;

                Vector3 start = b.t.position;
                Vector3 end = start + new Vector3(0f, 0f, Speed * dt);
                b.life -= dt;

                Asteroid hit = field.SweepBolt(start, end);
                if (hit != null)
                {
                    Vector3 hp = hit.transform.position + new Vector3(0f, 0f, -hit.radius * 0.8f);
                    b.active = false;
                    b.t.gameObject.SetActive(false);
                    field.Damage(hit, 1, hp);
                    continue;
                }

                b.t.position = end;
                if (b.life <= 0f || end.z > AsteroidField.SpawnZ + 20f)
                {
                    b.active = false;
                    b.t.gameObject.SetActive(false);
                }
            }
        }
    }
}
