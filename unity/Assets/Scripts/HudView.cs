using UnityEngine;
using UnityEngine.UI;

namespace HandDodger
{
    /// <summary>All on-screen UI (score, lives, bars, title, game over). Built from code with uGUI.</summary>
    public class HudView : MonoBehaviour
    {
        Font font;
        Canvas canvas;

        Text scoreText, bestText, comboText, sectorText, linkText;
        Text shieldLabel, novaLabel, warnText;
        Text titleText, subtitleText, legendText, keysText, hintText, resultText;
        Image shieldFill, novaFill, holdBack, holdFill, damageFlash, centerPanel;
        Image[] lifeIcons;
        Text livesLabel;

        float warnTimer;
        float comboPunch;
        int lastCombo = 1;
        float flashAlpha;
        float novaReadyPulse;
        bool novaReady;
        bool titleVisible;
        bool shieldLocked;
        float shieldValue;

        const float BarWidth = 420f, BarHeight = 16f;

        public void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 32);

            GameObject cgo = new GameObject("HUD Canvas");
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = cgo.transform;

            // full-screen damage flash (under everything else)
            damageFlash = MakeImage("DamageFlash", root, new Color(1f, 0.1f, 0.2f, 0f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            damageFlash.raycastTarget = false;

            // ---- top
            scoreText = MakeText("Score", root, 70, Palette.White, TextAnchor.UpperCenter, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(700f, 90f));
            bestText = MakeText("Best", root, 26, Palette.Hex("8FA6E0"), TextAnchor.UpperCenter, FontStyle.Normal,
                new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(600f, 36f));
            comboText = MakeText("Combo", root, 56, Palette.Magenta, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(300f, -58f), new Vector2(240f, 80f));
            sectorText = MakeText("Sector", root, 30, Palette.Cyan, TextAnchor.UpperRight, FontStyle.Bold,
                new Vector2(1f, 1f), new Vector2(-44f, -36f), new Vector2(420f, 44f));

            livesLabel = MakeText("LivesLabel", root, 22, Palette.Hex("8FA6E0"), TextAnchor.UpperLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(44f, -34f), new Vector2(200f, 30f));
            livesLabel.text = "HULL";
            lifeIcons = new Image[5];
            for (int i = 0; i < lifeIcons.Length; i++)
            {
                Image icon = MakeImage("Life" + i, root, Palette.Cyan, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(60f + i * 40f, -92f), new Vector2(22f, 22f));
                icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                lifeIcons[i] = icon;
            }

            // ---- bottom
            shieldLabel = MakeText("ShieldLabel", root, 22, Palette.Cyan, TextAnchor.LowerLeft, FontStyle.Bold,
                new Vector2(0f, 0f), new Vector2(60f, 96f), new Vector2(520f, 30f));
            shieldLabel.text = "SHIELD  (open palm)";
            shieldFill = MakeBar("ShieldBar", root, new Vector2(0f, 0f), new Vector2(60f, 70f), Palette.Cyan);

            novaLabel = MakeText("NovaLabel", root, 22, Palette.Gold, TextAnchor.LowerRight, FontStyle.Bold,
                new Vector2(1f, 0f), new Vector2(-60f, 96f), new Vector2(620f, 30f));
            novaLabel.text = "NOVA  (peace sign)";
            novaFill = MakeBar("NovaBar", root, new Vector2(1f, 0f), new Vector2(-60f - BarWidth, 70f), Palette.Gold);

            linkText = MakeText("Link", root, 24, Palette.Hex("8FA6E0"), TextAnchor.LowerCenter, FontStyle.Bold,
                new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(1200f, 36f));

            // ---- centre messages
            centerPanel = MakeImage("CenterPanel", root, new Color(0.02f, 0.03f, 0.10f, 0.0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1500f, 760f));
            centerPanel.raycastTarget = false;

            titleText = MakeText("Title", root, 140, Palette.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 235f), new Vector2(1700f, 190f));
            subtitleText = MakeText("Subtitle", root, 36, Palette.White, TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1500f, 50f));
            resultText = MakeText("Result", root, 54, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1500f, 80f));
            legendText = MakeText("Legend", root, 32, Palette.White, TextAnchor.UpperCenter, FontStyle.Normal,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1400f, 200f));
            keysText = MakeText("Keys", root, 22, Palette.Hex("7F93C9"), TextAnchor.MiddleCenter, FontStyle.Normal,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), new Vector2(1500f, 34f));
            hintText = MakeText("Hint", root, 40, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -165f), new Vector2(1600f, 60f));

            holdBack = MakeImage("HoldBack", root, new Color(1f, 1f, 1f, 0.15f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -212f), new Vector2(420f, 10f));
            holdFill = MakeImage("HoldFill", holdBack.transform, Palette.Gold, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

            warnText = MakeText("Warning", root, 64, Palette.Magenta, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1500f, 90f));

            legendText.text =
                "POINT  -  steer your ship\n" +
                "FIST  -  fire your cannons\n" +
                "OPEN PALM  -  energy shield\n" +
                "PEACE SIGN  -  NOVA bomb when charged";
            keysText.text = "Keyboard: WASD / arrows move   SPACE fire   SHIFT shield   E nova   P pause   M mute";

            SetScore(0, 0);
            SetCombo(1, 0f);
            SetLives(3);
            SetSector(1);
            SetShield(1f, false);
            SetNova(0f, false);
            HideCenter();
            warnText.text = "";
        }

        // ------------------------------------------------------------------ builders
        Text MakeText(string name, Transform parent, int size, Color color, TextAnchor align, FontStyle style,
            Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            t.raycastTarget = false;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = PivotFor(align, anchor);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.02f, 0.08f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static Vector2 PivotFor(TextAnchor a, Vector2 anchor)
        {
            // pivot follows the anchor so numbers line up with the screen edge they hang from
            return new Vector2(anchor.x, anchor.y);
        }

        Image MakeImage(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            return img;
        }

        Image MakeBar(string name, Transform parent, Vector2 anchor, Vector2 pos, Color color)
        {
            Image back = MakeImage(name + "Back", parent, new Color(1f, 1f, 1f, 0.12f), anchor, anchor, new Vector2(0f, 0f), pos, new Vector2(BarWidth, BarHeight));
            Image fill = MakeImage(name + "Fill", back.transform, color, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            return fill;
        }

        // ------------------------------------------------------------------ setters
        public void SetScore(int score, int best)
        {
            scoreText.text = score.ToString("D6");
            bestText.text = "BEST " + best.ToString("D6");
        }

        public void SetCombo(int multiplier, float timer01)
        {
            if (multiplier > lastCombo) comboPunch = 1f;
            lastCombo = multiplier;
            comboText.text = multiplier > 1 ? "x" + multiplier : "";
            Color c = comboText.color;
            c.a = Mathf.Lerp(0.45f, 1f, timer01);
            comboText.color = c;
        }

        public void SetLives(int lives)
        {
            for (int i = 0; i < lifeIcons.Length; i++) lifeIcons[i].enabled = i < lives;
        }

        public void SetSector(int sector)
        {
            sectorText.text = "SECTOR " + sector.ToString("D2");
        }

        public void SetShield(float value01, bool locked)
        {
            shieldValue = value01;
            shieldLocked = locked;
            shieldFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
            shieldFill.color = locked ? Palette.Magenta : (value01 < 0.25f ? Palette.Ember : Palette.Cyan);
            shieldLabel.text = locked ? "SHIELD  RECHARGING..." : "SHIELD  (open palm)";
        }

        public void SetNova(float value01, bool ready)
        {
            novaReady = ready;
            novaFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
            novaLabel.text = ready ? "NOVA READY  -  show a PEACE SIGN" : "NOVA  (peace sign)";
        }

        public void SetLink(PlayerInput input)
        {
            if (input.UsingHand)
            {
                linkText.text = "HAND LINKED   |   " + input.Gesture.ToString().ToUpperInvariant();
                linkText.color = Palette.Cyan;
            }
            else if (input.BridgeLinked)
            {
                linkText.text = "NO HAND IN VIEW  -  show your hand to the camera";
                linkText.color = Palette.Ember;
            }
            else
            {
                linkText.text = "KEYBOARD MODE   |   run python/gesture_sender.py for hand control";
                linkText.color = Palette.Hex("8FA6E0");
            }
        }

        public void SetHold(float value01)
        {
            bool show = titleVisible && value01 > 0.01f;
            holdBack.enabled = titleVisible;
            holdFill.enabled = show;
            holdFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
        }

        public void Warn(string message, float seconds = 1.8f)
        {
            warnText.text = message;
            warnTimer = seconds;
        }

        public void FlashDamage()
        {
            flashAlpha = 0.5f;
        }

        // ------------------------------------------------------------------ centre screens
        void HideCenter()
        {
            titleVisible = false;
            titleText.text = subtitleText.text = resultText.text = hintText.text = "";
            legendText.enabled = false;
            keysText.enabled = false;
            centerPanel.color = new Color(0f, 0f, 0f, 0f);
            holdBack.enabled = false;
            holdFill.enabled = false;
        }

        public void ShowPlaying()
        {
            HideCenter();
        }

        public void ShowTitle()
        {
            HideCenter();
            titleVisible = true;
            titleText.text = "HAND DODGER";
            titleText.color = Palette.Cyan;
            subtitleText.text = "PILOT A STARFIGHTER WITH YOUR BARE HAND";
            legendText.enabled = true;
            keysText.enabled = true;
            hintText.text = "HOLD AN OPEN PALM  (or press SPACE)  TO LAUNCH";
            centerPanel.color = new Color(0.02f, 0.03f, 0.10f, 0.45f);
        }

        public void ShowGameOver(int score, int best, bool newBest)
        {
            HideCenter();
            titleVisible = true;
            titleText.text = "SIGNAL LOST";
            titleText.color = Palette.Magenta;
            subtitleText.text = newBest ? "NEW PERSONAL BEST!" : "YOUR HULL HAS BEEN DESTROYED";
            resultText.text = "SCORE  " + score.ToString("D6") + (newBest ? "" : "     BEST  " + best.ToString("D6"));
            hintText.text = "HOLD AN OPEN PALM  (or press SPACE)  TO TRY AGAIN";
            centerPanel.color = new Color(0.10f, 0.01f, 0.05f, 0.45f);
        }

        public void ShowPaused()
        {
            HideCenter();
            titleVisible = false;
            titleText.text = "PAUSED";
            titleText.color = Palette.White;
            hintText.text = "press P to resume";
            centerPanel.color = new Color(0f, 0f, 0f, 0.35f);
        }

        // ------------------------------------------------------------------ animation
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float time = Time.unscaledTime;

            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 1.4f);
                damageFlash.color = new Color(1f, 0.1f, 0.2f, flashAlpha);
            }

            if (warnTimer > 0f)
            {
                warnTimer -= dt;
                float blink = 0.55f + 0.45f * Mathf.Sin(time * 14f);
                Color c = Palette.Magenta;
                c.a = warnTimer < 0.3f ? warnTimer / 0.3f : blink;
                warnText.color = c;
                if (warnTimer <= 0f) warnText.text = "";
            }

            if (comboPunch > 0f)
            {
                comboPunch = Mathf.MoveTowards(comboPunch, 0f, dt * 4f);
                comboText.rectTransform.localScale = Vector3.one * (1f + 0.5f * comboPunch);
            }

            if (titleVisible)
            {
                Color h = hintText.color;
                h.a = 0.65f + 0.35f * Mathf.Sin(time * 4f);
                hintText.color = h;
            }
            else if (hintText.text.Length > 0)
            {
                hintText.color = Palette.White;
            }

            novaReadyPulse = novaReady ? 0.7f + 0.3f * Mathf.Sin(time * 9f) : 1f;
            Color nc = Palette.Gold;
            novaFill.color = new Color(nc.r * novaReadyPulse, nc.g * novaReadyPulse, nc.b * novaReadyPulse, 1f);
            if (shieldLocked)
            {
                Color sc = Palette.Magenta;
                float p = 0.6f + 0.4f * Mathf.Sin(time * 10f);
                shieldFill.color = new Color(sc.r * p, sc.g * p, sc.b * p, 1f);
            }
        }
    }
}
