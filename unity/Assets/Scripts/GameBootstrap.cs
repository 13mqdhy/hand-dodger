using UnityEngine;
using UnityEngine.Rendering;

namespace HandDodger
{
    /// <summary>
    /// Builds the whole game from code when you press Play. The scene can be completely empty,
    /// or contain just one GameObject with this component (the Setup menu creates that scene).
    /// Assets/Scripts/GameBootstrap.cs is the best place to start reading the project.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance;
        string setupError;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (Instance != null) return;
            new GameObject("Hand Dodger").AddComponent<GameBootstrap>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (GraphicsSettings.currentRenderPipeline == null)
            {
                setupError = "Hand Dodger needs the Universal Render Pipeline (URP).\n\n" +
                             "Create the project from the \"Universal 3D\" template in Unity Hub, then copy the Assets folder in.";
                Debug.LogError(setupError);
                return;
            }

            Build();
        }

        void OnGUI()
        {
            if (setupError == null) return;
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 22;
            style.wordWrap = true;
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(40f, 40f, Screen.width - 80f, Screen.height - 80f), setupError, style);
        }

        static T[] FindAll<T>() where T : Object
        {
#if UNITY_2022_2_OR_NEWER
            return Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#else
            return Object.FindObjectsOfType<T>();
#endif
        }

        /// <summary>A template scene ships with its own camera, light and post-processing volume; ours replace them.</summary>
        void DisableSceneDefaults()
        {
            foreach (Camera c in FindAll<Camera>()) c.gameObject.SetActive(false);
            foreach (Light l in FindAll<Light>()) l.gameObject.SetActive(false);
            foreach (Volume v in FindAll<Volume>()) v.enabled = false;
        }

        T Child<T>(string name) where T : Component
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        void Build()
        {
            Application.runInBackground = true;
            Time.timeScale = 1f;
            DisableSceneDefaults();

            SpaceEnvironment env = Child<SpaceEnvironment>("Environment");
            env.Build();

            Fx fx = Child<Fx>("Effects");
            AudioManager audio = Child<AudioManager>("Audio");
            audio.Build();

            GestureReceiver receiver = Child<GestureReceiver>("Gesture Receiver");
            PlayerInput input = Child<PlayerInput>("Player Input");
            input.receiver = receiver;

            BulletSystem bullets = Child<BulletSystem>("Bullets");
            AsteroidField field = Child<AsteroidField>("Asteroid Field");
            PlayerShip ship = Child<PlayerShip>("Player Ship");
            bullets.Init(field);
            ship.Build(bullets);
            field.Init(ship);

            CameraRig cam = CameraRig.Create(ship.transform);
            cam.transform.SetParent(transform, true);

            PostFx post = Child<PostFx>("Post Processing");
            post.Build();

            HudView hud = Child<HudView>("HUD");
            hud.Build();

            GameManager gm = Child<GameManager>("Game Manager");
            gm.Init(receiver, input, ship, field, bullets, cam, post, hud, audio, env);
        }
    }
}
