using System.Collections;
using UnityEngine;

namespace HandDodger
{
    public enum GameState { Title, Playing, Dead, Paused }

    /// <summary>
    /// The director. It owns the run state (score, lives, combo, difficulty) and ticks every
    /// system in a fixed order each frame, so there is one place to read to understand the game.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        public GameState State { get; private set; }
        public bool Playing { get { return State == GameState.Playing; } }
        public float WorldSpeed { get; private set; }
        public float Difficulty01 { get; private set; }

        public AudioManager Audio { get; private set; }
        public CameraRig Cam { get; private set; }

        GestureReceiver receiver;
        PlayerInput input;
        PlayerShip ship;
        AsteroidField field;
        BulletSystem bullets;
        PostFx post;
        HudView hud;
        SpaceEnvironment env;

        // run state
        int score, best, lives, combo = 1, killsInCombo;
        float comboTimer, runTime, survivalAcc, deadTimer;
        const int StartLives = 3;
        const float ComboWindow = 2.6f;

        // things that must wait until the asteroid loop has finished
        bool pendingShipHit;
        Vector3 pendingHitPos;

        public void Init(GestureReceiver rx, PlayerInput inp, PlayerShip s, AsteroidField f, BulletSystem b,
            CameraRig cam, PostFx p, HudView h, AudioManager a, SpaceEnvironment e)
        {
            I = this;
            receiver = rx; input = inp; ship = s; field = f; bullets = b;
            Cam = cam; post = p; hud = h; Audio = a; env = e;

            best = PlayerPrefs.GetInt("HandDodger.Best", 0);
            WorldSpeed = 14f;
            lives = StartLives;
            EnterTitle();
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ states
        void EnterTitle()
        {
            State = GameState.Title;
            Time.timeScale = 1f;
            field.ResetField();
            bullets.ClearAll();
            ship.Respawn(true);
            hud.ShowTitle();
            hud.SetLives(StartLives);
            hud.SetScore(0, best);
            hud.SetCombo(1, 0f);
            Audio.SetMusicVolume(0.28f);
        }

        void StartRun()
        {
            score = 0; lives = StartLives; combo = 1; killsInCombo = 0;
            comboTimer = 0f; runTime = 0f; survivalAcc = 0f; deadTimer = 0f;
            pendingShipHit = false;
            Time.timeScale = 1f;

            field.ResetField();
            bullets.ClearAll();
            ship.Respawn(true);
            ship.Invuln = 1.5f;
            input.ResetHold();

            State = GameState.Playing;
            hud.ShowPlaying();
            hud.SetLives(lives);
            hud.SetSector(1);
            Audio.Play(Sfx.Start);
            Audio.SetMusicVolume(0.36f);
            Cam.Kick(6f);
        }

        void GameOver()
        {
            State = GameState.Dead;
            deadTimer = 0f;
            bool newBest = score > best;
            if (newBest)
            {
                best = score;
                PlayerPrefs.SetInt("HandDodger.Best", best);
                PlayerPrefs.Save();
            }

            Vector3 p = ship.transform.position;
            ship.Explode();
            Fx.I.Explosion(p, Palette.Cyan, 2.6f);
            Fx.I.Shockwave(p, Palette.Cyan, 18f, 0.8f);
            Fx.I.Shockwave(p, Palette.Magenta, 12f, 0.6f);
            Audio.Play(Sfx.ExplosionBig, 1f, 0.02f);
            Audio.Play(Sfx.GameOver);
            Audio.SetMusicVolume(0.12f);
            Audio.SetShieldHum(false);
            post.SetShield(false);
            Cam.AddTrauma(1f);
            hud.SetLives(0);
            hud.ShowGameOver(score, best, newBest);
            input.ResetHold();
            StartCoroutine(SlowMotion(0.3f, 0.9f));
        }

        IEnumerator SlowMotion(float scale, float realSeconds)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(realSeconds);
            if (State == GameState.Dead) Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ frame
        void Update()
        {
            float dt = Time.deltaTime;

            if (InputCompat.MutePressed) Audio.ToggleMute();

            switch (State)
            {
                case GameState.Title: UpdateTitle(dt); break;
                case GameState.Playing: UpdatePlaying(dt); break;
                case GameState.Dead: UpdateDead(dt); break;
                case GameState.Paused: UpdatePaused(); break;
            }

            if (State != GameState.Paused)
            {
                env.SetSpeed(WorldSpeed);
                Audio.SetIntensity(Mathf.Clamp01(WorldSpeed / 60f), Difficulty01);
                Audio.SetShieldHum(ship.ShieldActive);
                post.SetShield(ship.ShieldActive);
            }
            UpdateHud();
        }

        void UpdateTitle(float dt)
        {
            WorldSpeed = Mathf.MoveTowards(WorldSpeed, 16f, 30f * dt);
            Difficulty01 = 0f;
            ship.Tick(dt, input, false);
            field.Tick(dt, false, false);
            hud.SetHold(input.OpenHold01);
            if (input.StartRequested) StartRun();
        }

        void UpdatePlaying(float dt)
        {
            if (input.PausePressed)
            {
                State = GameState.Paused;
                Time.timeScale = 0f;
                hud.ShowPaused();
                return;
            }

            runTime += dt;
            Difficulty01 = Mathf.Clamp01(runTime / 150f);
            float targetSpeed = Mathf.Lerp(26f, 58f, Difficulty01);
            WorldSpeed = Mathf.MoveTowards(WorldSpeed, targetSpeed, 20f * dt);

            // survival score + slow passive nova charge
            survivalAcc += 8f * dt * combo;
            if (survivalAcc >= 1f)
            {
                int whole = (int)survivalAcc;
                score += whole;
                survivalAcc -= whole;
            }
            ship.AddNova(1.2f * dt);

            if (comboTimer > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) { combo = 1; killsInCombo = 0; }
            }

            ship.Tick(dt, input, true);
            bullets.Tick(dt);
            field.Tick(dt, true, true);

            // consequences of this frame's collisions (done after the loops so lists aren't modified mid-iteration)
            if (pendingShipHit)
            {
                pendingShipHit = false;
                ResolveShipHit();
            }
            hud.SetSector(1 + (int)(runTime / 30f));
        }

        void ResolveShipHit()
        {
            lives--;
            combo = 1; killsInCombo = 0; comboTimer = 0f;
            Vector3 p = ship.transform.position;

            Fx.I.Explosion(p + new Vector3(0f, 0f, 1.5f), Palette.Ember, 1.3f);
            Fx.I.Shockwave(p, Palette.Magenta, 7f, 0.45f);
            Cam.AddTrauma(0.95f);
            post.HitPulse();
            hud.FlashDamage();
            hud.SetLives(Mathf.Max(0, lives));
            Audio.Play(Sfx.PlayerHit, 1f, 0.02f);

            field.ClearNear(p, 7f);   // clear the area so you aren't hit twice in a row

            if (lives <= 0) GameOver();
            else ship.Invuln = 2.4f;
        }

        void UpdateDead(float dt)
        {
            deadTimer += Time.unscaledDeltaTime;
            WorldSpeed = Mathf.MoveTowards(WorldSpeed, 6f, 25f * dt);
            ship.Tick(dt, input, false);
            bullets.Tick(dt);
            field.Tick(dt, false, false);
            hud.SetHold(input.OpenHold01);
            if (deadTimer > 1.3f && input.StartRequested) StartRun();
        }

        void UpdatePaused()
        {
            if (input.PausePressed)
            {
                State = GameState.Playing;
                Time.timeScale = 1f;
                hud.ShowPlaying();
            }
        }

        void UpdateHud()
        {
            hud.SetScore(score, best);
            hud.SetCombo(combo, comboTimer / ComboWindow);
            hud.SetShield(ship.ShieldEnergy / 100f, ship.ShieldLocked);
            hud.SetNova(ship.NovaCharge / 100f, ship.NovaReady);
            hud.SetLink(input);
        }

        // ------------------------------------------------------------------ events from other systems
        public void ShowWarning(string text)
        {
            hud.Warn(text, 1.8f);
            Audio.Play(Sfx.Warning, 1f, 0f);
        }

        public void OnAsteroidDestroyed(Asteroid a, KillCause cause, Vector3 pos)
        {
            int basePoints = a.size == AsteroidSize.Large ? 40 : (a.size == AsteroidSize.Medium ? 70 : 100);
            float trauma = a.size == AsteroidSize.Large ? 0.38f : (a.size == AsteroidSize.Medium ? 0.18f : 0.08f);

            if (cause == KillCause.Bullet || cause == KillCause.Nova)
            {
                comboTimer = ComboWindow;
                killsInCombo++;
                if (killsInCombo % 4 == 0) combo = Mathf.Min(5, combo + 1);
                score += basePoints * combo;
                if (cause == KillCause.Bullet) ship.AddNova(a.size == AsteroidSize.Large ? 6f : 3f);
            }
            else if (cause == KillCause.Shield)
            {
                score += (basePoints / 2) * combo;
                ship.AddNova(2f);
            }

            Audio.Play(a.size == AsteroidSize.Large ? Sfx.ExplosionBig : Sfx.ExplosionSmall, a.size == AsteroidSize.Small ? 0.7f : 1f, 0.12f);
            if (cause != KillCause.Nova) Cam.AddTrauma(trauma);
        }

        public void OnShipHit(Vector3 where)
        {
            pendingShipHit = true;
            pendingHitPos = where;
        }

        public void OnShieldImpact(Vector3 where)
        {
            Cam.AddTrauma(0.22f);
            post.SmallPulse();
            Fx.I.Sparks(where, Palette.Cyan, 14);
        }

        public void OnCorePickup(Vector3 pos)
        {
            score += 300 * combo;
            ship.AddNova(25f);
            ship.AddShield(30f);
            Fx.I.Pickup(pos);
            Audio.Play(Sfx.Pickup, 1f, 0.02f);
            Cam.Kick(4f);
        }

        public void OnNovaReady()
        {
            Audio.Play(Sfx.NovaReady, 1f, 0f);
            hud.Warn("NOVA READY", 1.3f);
        }

        public void TriggerNova(Vector3 origin)
        {
            field.Nova(origin);
            Fx.I.Flash(origin, Palette.White, 14f, 0.4f);
            Fx.I.Shockwave(origin, Palette.White, 170f, 1.1f);
            Fx.I.Shockwave(origin, Palette.Gold, 120f, 0.9f);
            Fx.I.Burst(origin, Palette.Gold, 70, 40f, 0.7f, 1.2f);
            Audio.Play(Sfx.Nova, 1f, 0f);
            post.NovaPulse();
            Cam.AddTrauma(1f);
            Cam.Kick(12f);
        }
    }
}
