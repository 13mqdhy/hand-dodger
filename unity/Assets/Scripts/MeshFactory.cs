using System.Collections.Generic;
using UnityEngine;

namespace HandDodger
{
    /// <summary>
    /// Builds flat-shaded (faceted, low-poly) meshes from triangles. Every triangle gets its own
    /// vertices so lighting shows crisp facets. Triangles are auto-oriented to face away from an
    /// "inside" point, so you never have to think about winding order.
    /// </summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            Vector3 centroid = (a + b + c) / 3f;
            if (Vector3.Dot(n, centroid - inside) < 0f)
            {
                Vector3 t = b; b = c; c = t;
            }
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Tri(a, b, c, inside);
            Tri(a, c, d, inside);
        }

        /// <summary>
        /// A six-sided solid from 8 corners: 0-3 are the "bottom" loop, 4-7 the "top" loop
        /// (same order). Tapered, swept and sheared shapes all work.
        /// </summary>
        public void Hexa(Vector3[] p)
        {
            Vector3 c = Vector3.zero;
            for (int i = 0; i < 8; i++) c += p[i];
            c /= 8f;
            Quad(p[0], p[1], p[2], p[3], c);
            Quad(p[4], p[5], p[6], p[7], c);
            Quad(p[0], p[1], p[5], p[4], c);
            Quad(p[1], p[2], p[6], p[5], c);
            Quad(p[2], p[3], p[7], p[6], c);
            Quad(p[3], p[0], p[4], p[7], c);
        }

        /// <summary>A box-ish section running along +Z, from (z0, half-width w0, half-height h0) to (z1, w1, h1).</summary>
        public void Frustum(float z0, float w0, float h0, float z1, float w1, float h1, float x = 0f, float y = 0f)
        {
            Hexa(new[]
            {
                new Vector3(x - w0, y - h0, z0), new Vector3(x + w0, y - h0, z0),
                new Vector3(x + w1, y - h1, z1), new Vector3(x - w1, y - h1, z1),
                new Vector3(x - w0, y + h0, z0), new Vector3(x + w0, y + h0, z0),
                new Vector3(x + w1, y + h1, z1), new Vector3(x - w1, y + h1, z1),
            });
        }

        /// <summary>A flat wing-like slab: root leading/trailing edge to tip leading/trailing edge.</summary>
        public void Slab(Vector3 rootLead, Vector3 rootTrail, Vector3 tipTrail, Vector3 tipLead, float rootThick, float tipThick)
        {
            Vector3 r = new Vector3(0f, rootThick, 0f);
            Vector3 t = new Vector3(0f, tipThick, 0f);
            Hexa(new[]
            {
                rootLead - r, rootTrail - r, tipTrail - t, tipLead - t,
                rootLead + r, rootTrail + r, tipTrail + t, tipLead + t,
            });
        }

        public Mesh ToMesh(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    public static class MeshFactory
    {
        static Mesh sphere, quad;

        /// <summary>Unity's smooth sphere (used for the shield, planet and shockwaves).</summary>
        public static Mesh Sphere()
        {
            if (sphere == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere = go.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(go);
            }
            return sphere;
        }

        public static Mesh Quad()
        {
            if (quad == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad = go.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(go);
            }
            return quad;
        }

        // ------------------------------------------------------------------ ship
        public struct ShipParts
        {
            public Mesh hullDark, hullLight, glowCyan, glowMagenta, cockpit;
        }

        /// <summary>The player's fighter. Nose points along +Z, wings along X, up is +Y. About 3.4 long, 5.6 wide.</summary>
        public static ShipParts BuildShip()
        {
            ShipParts parts = new ShipParts();

            // dark centre body: fuselage rear -> mid -> pointed nose
            MeshBuilder dark = new MeshBuilder();
            dark.Frustum(-1.5f, 0.46f, 0.26f, 0.2f, 0.52f, 0.34f);
            dark.Frustum(0.2f, 0.52f, 0.34f, 1.9f, 0.05f, 0.05f);
            // tail fins, canted outwards
            for (int s = -1; s <= 1; s += 2)
            {
                dark.Hexa(new[]
                {
                    new Vector3(s * 0.40f, 0.20f, -1.45f), new Vector3(s * 0.52f, 0.20f, -1.45f),
                    new Vector3(s * 0.52f, 0.20f, -0.55f), new Vector3(s * 0.40f, 0.20f, -0.55f),
                    new Vector3(s * 0.78f, 1.05f, -1.45f), new Vector3(s * 0.86f, 1.05f, -1.45f),
                    new Vector3(s * 0.86f, 1.05f, -1.05f), new Vector3(s * 0.78f, 1.05f, -1.05f),
                });
            }
            parts.hullDark = dark.ToMesh("ShipHullDark");

            // lighter wings and engine pods
            MeshBuilder light = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                light.Slab(
                    new Vector3(s * 0.42f, -0.02f, 0.9f), new Vector3(s * 0.42f, -0.02f, -1.25f),
                    new Vector3(s * 2.75f, -0.22f, -1.35f), new Vector3(s * 2.75f, -0.22f, -0.55f),
                    0.13f, 0.04f);
                light.Frustum(-1.65f, 0.19f, 0.19f, 0.25f, 0.15f, 0.15f, s * 0.95f, -0.08f);
            }
            parts.hullLight = light.ToMesh("ShipHullLight");

            // cyan glow: engine nozzles + neon wing stripes (right side), magenta (left side)
            MeshBuilder cyan = new MeshBuilder();
            MeshBuilder mag = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                MeshBuilder b = s > 0 ? cyan : mag;
                b.Frustum(-1.72f, 0.14f, 0.14f, -1.62f, 0.15f, 0.15f, s * 0.95f, -0.08f);          // nozzle
                b.Frustum(-1.05f, 0.012f, 0.012f, -0.62f, 0.012f, 0.012f, s * 2.74f, -0.19f);      // wingtip light
                b.Slab(new Vector3(s * 0.62f, 0.12f, 0.55f), new Vector3(s * 0.62f, 0.12f, 0.45f),
                       new Vector3(s * 2.55f, -0.17f, -0.68f), new Vector3(s * 2.55f, -0.17f, -0.58f), 0.012f, 0.012f); // stripe
            }
            parts.glowCyan = cyan.ToMesh("ShipGlowCyan");
            parts.glowMagenta = mag.ToMesh("ShipGlowMagenta");

            MeshBuilder cockpit = new MeshBuilder();
            cockpit.Frustum(-0.45f, 0.24f, 0.17f, 0.35f, 0.17f, 0.1f, 0f, 0.36f);
            cockpit.Frustum(0.35f, 0.17f, 0.1f, 0.95f, 0.04f, 0.03f, 0f, 0.37f);
            parts.cockpit = cockpit.ToMesh("ShipCockpit");
            return parts;
        }

        // ------------------------------------------------------------------ asteroid
        static float Noise3(Vector3 p, float seed)
        {
            float a = Mathf.PerlinNoise(p.x + seed, p.y + seed * 0.7f);
            float b = Mathf.PerlinNoise(p.y + seed * 1.3f, p.z + seed);
            float c = Mathf.PerlinNoise(p.z + seed * 0.4f, p.x + seed * 1.9f);
            return (a + b + c) / 3f;
        }

        /// <summary>A lumpy, faceted rock with unit-ish radius.</summary>
        public static Mesh BuildAsteroid(int seed, int subdivisions)
        {
            System.Random rng = new System.Random(seed);
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] v =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Length; i++) v[i].Normalize();
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };

            List<Vector3[]> tris = new List<Vector3[]>();
            for (int i = 0; i < f.Length; i += 3) tris.Add(new[] { v[f[i]], v[f[i + 1]], v[f[i + 2]] });
            for (int level = 0; level < subdivisions; level++)
            {
                List<Vector3[]> next = new List<Vector3[]>();
                foreach (Vector3[] tri in tris)
                {
                    Vector3 ab = ((tri[0] + tri[1]) * 0.5f).normalized;
                    Vector3 bc = ((tri[1] + tri[2]) * 0.5f).normalized;
                    Vector3 ca = ((tri[2] + tri[0]) * 0.5f).normalized;
                    next.Add(new[] { tri[0], ab, ca });
                    next.Add(new[] { tri[1], bc, ab });
                    next.Add(new[] { tri[2], ca, bc });
                    next.Add(new[] { ab, bc, ca });
                }
                tris = next;
            }

            float s1 = (float)rng.NextDouble() * 50f;
            float s2 = (float)rng.NextDouble() * 50f;
            Vector3 squash = new Vector3(
                0.82f + (float)rng.NextDouble() * 0.36f,
                0.80f + (float)rng.NextDouble() * 0.36f,
                0.82f + (float)rng.NextDouble() * 0.36f);

            MeshBuilder mb = new MeshBuilder();
            foreach (Vector3[] tri in tris)
            {
                Vector3[] p = new Vector3[3];
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = tri[i];
                    float r = 1f + 0.34f * (Noise3(d * 1.35f, s1) * 2f - 1f) + 0.11f * (Noise3(d * 3.4f, s2) * 2f - 1f);
                    p[i] = Vector3.Scale(d * r, squash);
                }
                mb.Tri(p[0], p[1], p[2], Vector3.zero);
            }
            return mb.ToMesh("Asteroid" + seed);
        }

        // ------------------------------------------------------------------ small shapes
        /// <summary>Elongated diamond used for energy cores (tall along Y).</summary>
        public static Mesh BuildCrystal()
        {
            MeshBuilder mb = new MeshBuilder();
            Vector3 top = new Vector3(0, 1.25f, 0), bot = new Vector3(0, -1.25f, 0);
            Vector3[] ring = { new Vector3(0.62f, 0, 0), new Vector3(0, 0, 0.62f), new Vector3(-0.62f, 0, 0), new Vector3(0, 0, -0.62f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                mb.Tri(top, a, b, Vector3.zero);
                mb.Tri(bot, a, b, Vector3.zero);
            }
            return mb.ToMesh("Crystal");
        }

        /// <summary>Thin long diamond used for laser bolts (long along Z).</summary>
        public static Mesh BuildBolt()
        {
            MeshBuilder mb = new MeshBuilder();
            Vector3 front = new Vector3(0, 0, 1.1f), back = new Vector3(0, 0, -1.1f);
            float r = 0.09f;
            Vector3[] ring = { new Vector3(r, 0, 0), new Vector3(0, r, 0), new Vector3(-r, 0, 0), new Vector3(0, -r, 0) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                mb.Tri(front, a, b, Vector3.zero);
                mb.Tri(back, a, b, Vector3.zero);
            }
            return mb.ToMesh("Bolt");
        }
    }
}
