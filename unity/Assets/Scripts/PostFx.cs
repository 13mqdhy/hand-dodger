using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HandDodger
{
    /// <summary>
    /// The global post-processing look: bloom for the neon glow, ACES tonemapping, a soft vignette
    /// and colour grading, plus short pulses (chromatic aberration, red vignette) on impacts.
    /// </summary>
    public class PostFx : MonoBehaviour
    {
        Volume volume;
        Bloom bloom;
        Vignette vignette;
        ChromaticAberration chroma;
        ColorAdjustments color;

        float hitPulse;     // 0..1, red flash after being hit
        float aberration;   // 0..1, chromatic aberration spike
        float flashPulse;   // 0..1, white-ish flash (nova)
        float shieldGlow;   // 0..1 smoothed
        bool shieldOn;

        static readonly Color calmVignette = new Color(0.02f, 0.03f, 0.12f);

        public void Build()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(0.85f, 0.92f, 1f));

            Tonemapping tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(calmVignette);

            color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(14f);
            color.contrast.Override(10f);
            color.postExposure.Override(0.05f);

            chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.04f);

            volume.sharedProfile = profile;
        }

        public void HitPulse()
        {
            hitPulse = 1f;
            aberration = 1f;
        }

        public void NovaPulse()
        {
            flashPulse = 1f;
            aberration = Mathf.Max(aberration, 0.8f);
        }

        public void SmallPulse()
        {
            aberration = Mathf.Max(aberration, 0.35f);
        }

        public void SetShield(bool on)
        {
            shieldOn = on;
        }

        void Update()
        {
            if (volume == null) return;
            float dt = Time.unscaledDeltaTime;
            hitPulse = Mathf.MoveTowards(hitPulse, 0f, dt * 1.6f);
            aberration = Mathf.MoveTowards(aberration, 0f, dt * 2.2f);
            flashPulse = Mathf.MoveTowards(flashPulse, 0f, dt * 2.5f);
            shieldGlow = Mathf.MoveTowards(shieldGlow, shieldOn ? 1f : 0f, dt * 5f);

            chroma.intensity.value = 0.04f + aberration * 0.55f;
            vignette.intensity.value = 0.32f + hitPulse * 0.3f + shieldGlow * 0.06f;
            vignette.color.value = Color.Lerp(Color.Lerp(calmVignette, new Color(0.0f, 0.25f, 0.35f), shieldGlow), new Color(0.75f, 0.03f, 0.10f), hitPulse);
            bloom.intensity.value = 0.85f + flashPulse * 1.6f + shieldGlow * 0.15f;
            color.postExposure.value = 0.05f + flashPulse * 0.9f;
        }
    }
}
