using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HandDodger
{
    /// <summary>
    /// Third-person chase camera: follows the ship loosely (parallax), rolls with the turn,
    /// kicks the field of view with speed and shakes on impacts.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Transform target;

        public float baseFov = 64f;
        float trauma;
        float fovKick;
        float roll;
        Vector3 smoothPos;
        float seed;

        public static CameraRig Create(Transform ship)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            CameraRig rig = go.AddComponent<CameraRig>();
            rig.Cam = cam;
            rig.target = ship;

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Void;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3000f;
            cam.fieldOfView = rig.baseFov;
            cam.allowHDR = true;

            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            rig.smoothPos = new Vector3(0f, 2.4f, -10.5f);
            go.transform.position = rig.smoothPos;
            rig.seed = Random.value * 100f;
            return rig;
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        public void Kick(float fov)
        {
            fovKick = Mathf.Max(fovKick, fov);
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            float dtGame = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 p = target.position;

            Vector3 desired = new Vector3(p.x * 0.5f, 2.5f + p.y * 0.4f, -10.8f);
            smoothPos = Vector3.Lerp(smoothPos, desired, 1f - Mathf.Exp(-6f * Mathf.Max(dtGame, 0.0001f)));

            // shake
            trauma = Mathf.Max(0f, trauma - dt * 1.5f);
            float shake = trauma * trauma;
            float t = Time.unscaledTime * 38f;
            Vector3 shakeOffset = new Vector3(
                (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f,
                (Mathf.PerlinNoise(seed + 10f, t) - 0.5f) * 2f, 0f) * shake * 0.9f;
            float shakeRoll = (Mathf.PerlinNoise(seed + 20f, t) - 0.5f) * 2f * shake * 6f;

            Vector3 look = new Vector3(p.x * 0.75f, p.y * 0.6f + 0.3f, 28f);
            transform.position = smoothPos + shakeOffset;
            Vector3 dir = look - transform.position;
            Quaternion q = Quaternion.LookRotation(dir, Vector3.up);

            float rollTarget = 0f;
            PlayerShip ship = target.GetComponent<PlayerShip>();
            if (ship != null) rollTarget = Mathf.Clamp(-ship.Velocity.x * 0.25f, -5f, 5f);
            roll = Mathf.Lerp(roll, rollTarget, 1f - Mathf.Exp(-5f * dt));
            transform.rotation = q * Quaternion.Euler(0f, 0f, roll + shakeRoll);

            fovKick = Mathf.MoveTowards(fovKick, 0f, dt * 30f);
            float speedFov = GameManager.I != null ? (GameManager.I.WorldSpeed - 24f) * 0.09f : 0f;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, baseFov + speedFov + fovKick, 1f - Mathf.Exp(-8f * dt));
        }
    }
}
