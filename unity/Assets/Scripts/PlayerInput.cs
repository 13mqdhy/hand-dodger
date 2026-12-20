using UnityEngine;

namespace HandDodger
{
    /// <summary>
    /// One place that answers "what does the player want right now?" - from the hand if the
    /// Python bridge is linked and sees a hand, otherwise from the keyboard.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerInput : MonoBehaviour
    {
        public GestureReceiver receiver;

        /// <summary>A hand is visible and the bridge is linked.</summary>
        public bool UsingHand { get; private set; }
        public bool BridgeLinked { get { return receiver != null && receiver.Linked; } }
        public HandGesture Gesture { get; private set; }

        /// <summary>Absolute steering target 0..1 (only meaningful when UsingHand).</summary>
        public Vector2 Aim01 { get; private set; }
        /// <summary>Keyboard steering, -1..1 (only when no hand).</summary>
        public Vector2 MoveAxis { get; private set; }

        public bool Fire { get; private set; }
        public bool Shield { get; private set; }
        public bool NovaPressed { get; private set; }
        public bool PausePressed { get; private set; }

        /// <summary>True for one frame when the player asks to start or restart (Space/Enter, or open palm held).</summary>
        public bool StartRequested { get; private set; }
        /// <summary>0..1 progress of holding an open palm (shown as a bar on the title screen).</summary>
        public float OpenHold01 { get { return Mathf.Clamp01(openHold / holdSeconds); } }

        public float holdSeconds = 0.8f;
        float openHold;
        HandGesture lastGesture;

        void Update()
        {
            HandState s = receiver != null ? receiver.Current : new HandState();
            UsingHand = receiver != null && receiver.HasHand;
            Gesture = UsingHand ? s.gesture : HandGesture.None;

            Aim01 = UsingHand ? new Vector2(s.x, s.y) : new Vector2(0.5f, 0.5f);
            MoveAxis = UsingHand ? Vector2.zero : InputCompat.Move;

            Fire = InputCompat.FireHeld || Gesture == HandGesture.Fist;
            Shield = InputCompat.ShieldHeld || Gesture == HandGesture.Open;
            NovaPressed = InputCompat.NovaPressed || (Gesture == HandGesture.Peace && lastGesture != HandGesture.Peace);
            PausePressed = InputCompat.PausePressed;

            if (Gesture == HandGesture.Open) openHold += Time.unscaledDeltaTime;
            else openHold = Mathf.Max(0f, openHold - Time.unscaledDeltaTime * 2f);

            StartRequested = InputCompat.StartPressed;
            if (openHold >= holdSeconds)
            {
                StartRequested = true;
                openHold = 0f;
            }
            lastGesture = Gesture;
        }

        public void ResetHold()
        {
            openHold = 0f;
        }
    }
}
