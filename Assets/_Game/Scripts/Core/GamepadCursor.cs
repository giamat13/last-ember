using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace LastEmber.Core
{
    /// <summary>Menus with a gamepad: the left stick moves the mouse pointer, A clicks, the right stick scrolls.
    /// Also tracks which device was used last, so key hints match it.</summary>
    public class GamepadCursor : MonoBehaviour
    {
        private const float ScreensPerSecond = 0.9f; // screen heights
        private const float ScrollPerSecond = 12f;
        /// <summary>The virtual gamepad of the on-screen controls: not a gamepad in the player's hands.</summary>
        public static Gamepad TouchPad;
        private bool held;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("GamepadCursor", typeof(GamepadCursor)));

        private void Update()
        {
            var pad = Gamepad.current == TouchPad ? null : Gamepad.current;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (pad != null && (pad.leftStick.ReadValue() != Vector2.zero || pad.rightStick.ReadValue() != Vector2.zero || AnyButton(pad)))
                Loc.UsingGamepad = true;
            else if (pad == null || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) || (keyboard != null && keyboard.anyKey.wasPressedThisFrame))
                Loc.UsingGamepad = false;

            // A would otherwise also "submit" the last clicked button: the pointer is the only gamepad UI input.
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = Gamepad.current == null || (pad != null && mouse == null);
            if (mouse == null) return;

            bool menu = pad != null && Cursor.visible;
            bool press = menu && pad.buttonSouth.isPressed;
            Vector2 move = menu ? pad.leftStick.ReadValue() : Vector2.zero;
            float scroll = menu ? pad.rightStick.ReadValue().y : 0f;
            // A held button that closed the menu must still be released.
            if (move == Vector2.zero && scroll == 0f && press == held) return;

            float dt = Time.unscaledDeltaTime;
            Vector2 old = mouse.position.ReadValue();
            Vector2 pos = old + move * (ScreensPerSecond * Screen.height * dt);
            pos = new Vector2(Mathf.Clamp(pos.x, 0f, Screen.width), Mathf.Clamp(pos.y, 0f, Screen.height));
            if (move != Vector2.zero) mouse.WarpCursorPosition(pos);
            var state = new MouseState { position = pos, delta = pos - old, scroll = new Vector2(0f, scroll * ScrollPerSecond * dt) };
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, press));
            held = press;
        }

        private static bool AnyButton(Gamepad pad)
        {
            foreach (var control in pad.allControls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b.wasPressedThisFrame) return true;
            return false;
        }
    }
}
