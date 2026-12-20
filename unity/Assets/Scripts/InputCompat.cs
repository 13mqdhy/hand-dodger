using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HandDodger
{
    /// <summary>
    /// Keyboard fallback controls. Works whichever Unity input system the project uses
    /// (old Input Manager, new Input System, or both), so you never see
    /// "InvalidOperationException: You are trying to read Input using the UnityEngine.Input class".
    /// Keys: arrows / WASD move, Space fire, Shift shield, E or Q nova, Space/Enter start, P pause.
    /// </summary>
    public static class InputCompat
    {
#if ENABLE_INPUT_SYSTEM
        static bool Held(Key k)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb[k].isPressed;
        }

        static bool Down(Key k)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb[k].wasPressedThisFrame;
        }

        public static bool LeftHeld   { get { return Held(Key.LeftArrow)  || Held(Key.A); } }
        public static bool RightHeld  { get { return Held(Key.RightArrow) || Held(Key.D); } }
        public static bool UpHeld     { get { return Held(Key.UpArrow)    || Held(Key.W); } }
        public static bool DownHeld   { get { return Held(Key.DownArrow)  || Held(Key.S); } }
        public static bool FireHeld   { get { return Held(Key.Space); } }
        public static bool ShieldHeld { get { return Held(Key.LeftShift) || Held(Key.RightShift); } }
        public static bool NovaPressed  { get { return Down(Key.E) || Down(Key.Q); } }
        public static bool StartPressed { get { return Down(Key.Space) || Down(Key.Enter); } }
        public static bool PausePressed { get { return Down(Key.P) || Down(Key.Escape); } }
        public static bool MutePressed  { get { return Down(Key.M); } }
#else
        public static bool LeftHeld   { get { return Input.GetKey(KeyCode.LeftArrow)  || Input.GetKey(KeyCode.A); } }
        public static bool RightHeld  { get { return Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D); } }
        public static bool UpHeld     { get { return Input.GetKey(KeyCode.UpArrow)    || Input.GetKey(KeyCode.W); } }
        public static bool DownHeld   { get { return Input.GetKey(KeyCode.DownArrow)  || Input.GetKey(KeyCode.S); } }
        public static bool FireHeld   { get { return Input.GetKey(KeyCode.Space); } }
        public static bool ShieldHeld { get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); } }
        public static bool NovaPressed  { get { return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Q); } }
        public static bool StartPressed { get { return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return); } }
        public static bool PausePressed { get { return Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape); } }
        public static bool MutePressed  { get { return Input.GetKeyDown(KeyCode.M); } }
#endif

        public static Vector2 Move
        {
            get
            {
                float x = (RightHeld ? 1f : 0f) - (LeftHeld ? 1f : 0f);
                float y = (UpHeld ? 1f : 0f) - (DownHeld ? 1f : 0f);
                return new Vector2(x, y);
            }
        }
    }
}
