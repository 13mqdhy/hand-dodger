using System.Collections.Generic;
using UnityEngine;

namespace HandDodger
{
    /// <summary>
    /// Spawns and moves all asteroids and energy cores, and answers collision questions.
    /// The world "scrolls": the ship stays at z = 0 and everything flies towards it.
    /// </summary>
    public class AsteroidField : MonoBehaviour
    {
        public const float SpawnZ = 150f;
        public const float DespawnZ = -16f;

        readonly List<Asteroid> asteroids = new List<Asteroid>();
        readonly List<EnergyCore> cores = new List<EnergyCore>();
        PlayerShip ship;

        float spawnTimer = 1.5f;
        float coreTimer = 6f;
        float wallTimer = 24f;
        float wallWarn = -1f;
        int seedCounter = 1;

        public int Count { get { return asteroids.Count; } }

        public void Init(PlayerShip s)
        {
            ship = s;
        }

        public void ResetField()
        {
            ClearAll();
            spawnTimer = 1.5f;
            coreTimer = 6f;
            wallTimer = 24f;
            wallWarn = -1f;
        }

        // ------------------------------------------------------------------ per frame
        public void Tick(float dt, bool spawning, bool shipVulnerable)
        {
            GameManager gm = GameManager.I;
            float speed = gm.WorldSpeed;
            float diff = gm.Difficulty01;

            if (spawning)
            {
                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    SpawnGroup(diff, speed);
                    spawnTimer = Mathf.Lerp(1.15f, 0.40f, diff) * Random.Range(0.8f, 1.25f);
                }

                coreTimer -= dt;
                if (coreTimer <= 0f)
                {
                    SpawnCore();
                    coreTimer = Random.Range(7f, 11f);
                }

                if (wallWarn < 0f)
                {
                    wallTimer -= dt;
                    if (wallTimer <= 1.8f)
                    {
                        wallWarn = 1.8f;
                        gm.ShowWarning("INCOMING WALL");
                    }
                }
                else
                {
                    wallWarn -= dt;
                    if (wallWarn <= 0f)
                    {
                        SpawnWall();
                        wallWarn = -1f;
                        wallTimer = Mathf.Lerp(24f, 13f, diff);
                    }
                }
            }

            Vector3 shipPrev = ship.PrevPosition;
            Vector3 shipNow = ship.transform.position;

            for (int i = asteroids.Count - 1; i >= 0; i--)
            {
                Asteroid a = asteroids[i];
                if (a == null) { asteroids.RemoveAt(i); continue; }
                a.Tick(dt, speed);

                if (a.novaTimer >= 0f)
                {
                    a.novaTimer -= dt;
                    if (a.novaTimer < 0f) { Kill(a, KillCause.Nova); continue; }
                }

                if (a.transform.position.z < DespawnZ)
                {
                    asteroids.RemoveAt(i);
                    Destroy(a.gameObject);
                    continue;
                }

                if (!ship.Alive) continue;
                Vector3 aNow = a.transform.position;
                Vector3 aPrev = aNow - a.lastDelta;

                if (ship.ShieldActive)
                {
                    if (Sweep.Hit(shipPrev, shipNow, aPrev, aNow, PlayerShip.ShieldRadius + a.HitRadius * 0.6f))
                    {
                        ship.AbsorbImpact(8f + a.radius * 6f, aNow);
                        Kill(a, KillCause.Shield);
                    }
                }
                else if (shipVulnerable && ship.Invuln <= 0f)
                {
                    if (Sweep.Hit(shipPrev, shipNow, aPrev, aNow, PlayerShip.HitRadius + a.HitRadius))
                    {
                        gm.OnShipHit(aNow);
                        Kill(a, KillCause.Cleared);
                    }
                }
            }

            for (int i = cores.Count - 1; i >= 0; i--)
            {
                EnergyCore c = cores[i];
                if (c == null) { cores.RemoveAt(i); continue; }
                c.Tick(dt, speed);
                Vector3 cNow = c.transform.position;
                if (ship.Alive && gm.Playing && Sweep.Hit(shipPrev, shipNow, cNow - c.lastDelta, cNow, EnergyCore.PickupRadius + PlayerShip.HitRadius * 0.5f))
                {
                    cores.RemoveAt(i);
                    gm.OnCorePickup(cNow);
                    Destroy(c.gameObject);
                    continue;
                }
                if (cNow.z < DespawnZ)
                {
                    cores.RemoveAt(i);
                    Destroy(c.gameObject);
                }
            }
        }

        // ------------------------------------------------------------------ spawning
        Asteroid Create(AsteroidSize size, Vector3 pos, Vector3 lateral)
        {
            GameObject go = new GameObject("Asteroid_" + size);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            Asteroid a = go.AddComponent<Asteroid>();
            a.Init(size, seedCounter++ * 13 + 5);
            a.lateral = lateral;
            asteroids.Add(a);
            return a;
        }

        AsteroidSize RollSize(float diff)
        {
            float r = Random.value;
            float large = 0.22f + 0.18f * diff;
            float medium = 0.42f;
            if (r < large) return AsteroidSize.Large;
            if (r < large + medium) return AsteroidSize.Medium;
            return AsteroidSize.Small;
        }

        void SpawnGroup(float diff, float speed)
        {
            float r = Random.value;
            int count = r < 0.55f ? 1 : (r < 0.88f ? 2 : 3);
            float travel = SpawnZ / Mathf.Max(speed, 1f);
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = new Vector3(Random.Range(-10.5f, 10.5f), Random.Range(-5.6f, 5.6f), SpawnZ + i * Random.Range(6f, 14f));
                Vector3 lateral;
                if (Random.value < 0.35f + 0.35f * diff)
                {
                    // aimed roughly at where the ship is now, so standing still is punished
                    Vector3 target = ship.transform.position + new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(-1.5f, 1.5f), 0f);
                    lateral = new Vector3((target.x - pos.x) / travel, (target.y - pos.y) / travel, 0f);
                    lateral = Vector3.ClampMagnitude(lateral, 13f);
                }
                else
                {
                    lateral = new Vector3(Random.Range(-2f, 2f), Random.Range(-1.2f, 1.2f), 0f);
                }
                Create(RollSize(diff), pos, lateral);
            }
        }

        void SpawnWall()
        {
            int cols = 5, rows = 4;
            int gapC = Random.Range(0, cols), gapR = Random.Range(0, rows);
            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    if (c == gapC && r == gapR) continue;
                    float x = (c - (cols - 1) * 0.5f) * 4.6f;
                    float y = (r - (rows - 1) * 0.5f) * 3.3f;
                    Create(AsteroidSize.Medium, new Vector3(x, y, SpawnZ), Vector3.zero);
                }
            }
        }

        void SpawnCore()
        {
            GameObject go = new GameObject("EnergyCore");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(Random.Range(-7f, 7f), Random.Range(-3.5f, 3.5f), SpawnZ);
            EnergyCore c = go.AddComponent<EnergyCore>();
            c.Init();
            cores.Add(c);
        }

        // ------------------------------------------------------------------ combat queries
        /// <summary>Returns the first asteroid the bolt passed through this frame (swept test), or null.</summary>
        public Asteroid SweepBolt(Vector3 boltStart, Vector3 boltEnd)
        {
            for (int i = 0; i < asteroids.Count; i++)
            {
                Asteroid a = asteroids[i];
                if (a == null || a.Dead || a.novaTimer >= 0f) continue;
                Vector3 aNow = a.transform.position;
                if (aNow.z > boltEnd.z + 40f) continue; // far ahead of this bolt: skip cheaply
                if (Sweep.Hit(boltStart, boltEnd, aNow - a.lastDelta, aNow, a.BoltRadius))
                    return a;
            }
            return null;
        }

        public void Damage(Asteroid a, int dmg, Vector3 hitPoint)
        {
            if (a == null || a.Dead) return;
            a.hp -= dmg;
            if (a.hp <= 0)
            {
                Kill(a, KillCause.Bullet);
            }
            else
            {
                a.Hit();
                Fx.I.Sparks(hitPoint, a.HazardColor, 9);
                GameManager.I.Audio.Play(Sfx.Hit);
            }
        }

        public void Kill(Asteroid a, KillCause cause)
        {
            if (a == null || a.Dead) return;
            a.Dead = true;
            asteroids.Remove(a);

            Vector3 pos = a.transform.position;
            float scale = a.size == AsteroidSize.Large ? 1.6f : (a.size == AsteroidSize.Medium ? 1.0f : 0.6f);
            Fx.I.Explosion(pos, a.HazardColor, scale);
            GameManager.I.OnAsteroidDestroyed(a, cause, pos);

            // big rocks split into two smaller ones when shot
            if (cause == KillCause.Bullet && a.size != AsteroidSize.Small)
            {
                AsteroidSize child = a.size == AsteroidSize.Large ? AsteroidSize.Medium : AsteroidSize.Small;
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    Vector3 offset = new Vector3(side * a.radius * 0.45f, Random.Range(-0.4f, 0.4f), 0f);
                    Vector3 lat = a.lateral + new Vector3(side * Random.Range(3f, 6f), Random.Range(-3f, 3f), 0f);
                    Asteroid c = Create(child, pos + offset, lat);
                    c.Hit();
                }
            }
            Destroy(a.gameObject);
        }

        /// <summary>Wipes everything on screen in a wave that spreads out from the ship.</summary>
        public void Nova(Vector3 origin)
        {
            for (int i = 0; i < asteroids.Count; i++)
            {
                Asteroid a = asteroids[i];
                if (a == null || a.Dead) continue;
                a.novaTimer = Vector3.Distance(a.transform.position, origin) / 95f;
            }
        }

        public void ClearNear(Vector3 center, float radius)
        {
            for (int i = asteroids.Count - 1; i >= 0; i--)
            {
                Asteroid a = asteroids[i];
                if (a == null) continue;
                if ((a.transform.position - center).sqrMagnitude < radius * radius)
                    Kill(a, KillCause.Cleared);
            }
        }

        public void ClearAll()
        {
            for (int i = asteroids.Count - 1; i >= 0; i--) if (asteroids[i] != null) Destroy(asteroids[i].gameObject);
            for (int i = cores.Count - 1; i >= 0; i--) if (cores[i] != null) Destroy(cores[i].gameObject);
            asteroids.Clear();
            cores.Clear();
        }
    }
}
