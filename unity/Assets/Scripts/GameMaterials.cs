using UnityEngine;
using UnityEngine.Rendering;

namespace HandDodger
{
    /// <summary>Creates every material the game uses, from the palette. Nothing is imported.</summary>
    public static class GameMaterials
    {
        static Material baseLit;
        static Shader glowShader, fresnelShader, planetShader;

        static Shader Load(string resourceName, string shaderName)
        {
            Shader s = Resources.Load<Shader>("HandDodger/" + resourceName);
            if (s == null) s = Shader.Find(shaderName);
            if (s == null) Debug.LogError("Hand Dodger: shader '" + shaderName + "' not found. Is the Resources/HandDodger folder intact?");
            return s;
        }

        static Shader GlowShader     { get { if (glowShader == null)    glowShader    = Load("HandDodgerGlow",    "HandDodger/Glow");    return glowShader; } }
        static Shader FresnelShader  { get { if (fresnelShader == null) fresnelShader = Load("HandDodgerFresnel", "HandDodger/Fresnel"); return fresnelShader; } }
        static Shader PlanetShader   { get { if (planetShader == null)  planetShader  = Load("HandDodgerPlanet",  "HandDodger/Planet");  return planetShader; } }

        /// <summary>The URP "Lit" material the project already ships with; copying it avoids Shader.Find stripping in builds.</summary>
        static Material BaseLit()
        {
            if (baseLit != null) return baseLit;
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null) baseLit = rp.defaultMaterial;
            if (baseLit == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit == null) lit = Shader.Find("Standard");
                baseLit = new Material(lit);
            }
            return baseLit;
        }

        public static bool UsingUrp
        {
            get { return GraphicsSettings.currentRenderPipeline != null; }
        }

        /// <summary>Physically-based surface (ship hull, rocks). Optional HDR emission.</summary>
        public static Material Lit(Color albedo, float metallic, float smoothness, Color emission)
        {
            Material m = new Material(BaseLit());
            m.SetColor("_BaseColor", albedo);
            m.SetColor("_Color", albedo);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Glossiness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        /// <summary>A solid surface that glows (cockpit, engine nozzles, energy cores). Intensity above 1 makes Bloom fire.</summary>
        public static Material Emissive(Color color, float intensity)
        {
            Color baseCol = new Color(color.r * 0.25f, color.g * 0.25f, color.b * 0.25f, 1f);
            Color emit = new Color(color.r * intensity, color.g * intensity, color.b * intensity, 1f);
            return Lit(baseCol, 0.2f, 0.7f, emit);
        }

        /// <summary>Soft round additive glow (halos, particles, nebula clouds).</summary>
        public static Material Glow(Color tint, float intensity, float softness)
        {
            Material m = new Material(GlowShader);
            m.SetColor("_Tint", tint);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Softness", softness);
            return m;
        }

        /// <summary>Glowing rim; power 0 gives a flat unlit glow.</summary>
        public static Material Fresnel(Color color, float power, float intensity, float fill, float scan)
        {
            Material m = new Material(FresnelShader);
            m.SetColor("_Color", color);
            m.SetFloat("_Power", power);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Fill", fill);
            m.SetFloat("_Scan", scan);
            return m;
        }

        public static Material Planet(Color a, Color b, Color atmosphere, Vector3 lightDir)
        {
            Material m = new Material(PlanetShader);
            m.SetColor("_ColorA", a);
            m.SetColor("_ColorB", b);
            m.SetColor("_ColorC", atmosphere);
            m.SetVector("_LightDir", new Vector4(lightDir.x, lightDir.y, lightDir.z, 0f));
            return m;
        }
    }
}
