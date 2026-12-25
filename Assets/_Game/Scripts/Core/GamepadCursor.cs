using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace LastEmber.Core
{
    /// <summary>Menus with a gamepad: the left stick moves the mouse pointer, the d-pad jumps to the next button, A clicks, the
    /// right stick scrolls. With a keyboard: the arrow keys jump to the next button, Enter clicks.
    /// Also tracks which device was used last, so key hints match it.</summary>
    public class GamepadCursor : MonoBehaviour
    {
        private const float ScreensPerSecond = 0.9f; // screen heights
        private const float ScrollPerSecond = 12f;
        /// <summary>The virtual gamepad of the on-screen controls: not a gamepad in the player's hands.</summary>
        public static Gamepad TouchPad;
        private const float RepeatAfter = 0.4f, RepeatEvery = 0.12f; // seconds, an arrow held down
        private bool held, entered;
        private Vector2 stepping;
        private float nextStep;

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
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = mouse == null && (Gamepad.current == null || pad != null);
            if (mouse == null) return;

            bool menu = pad != null && Cursor.visible;
            var keys = Cursor.visible ? keyboard : null;
            bool enter = keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed);
            // Enter in a text box belongs to the box, also while the key is still down after it closed
            if (enter && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) entered = !MenuNavigation.Typing;
            else if (!enter) entered = false;
            bool press = (menu && pad.buttonSouth.isPressed) || entered;
            Vector2 move = menu ? pad.leftStick.ReadValue() : Vector2.zero;
            float scroll = menu ? pad.rightStick.ReadValue().y : 0f;
            bool jumped = Jump(menu ? pad : null, keys, mouse.position.ReadValue(), out var target);
            // A held button that closed the menu must still be released.
            if (move == Vector2.zero && scroll == 0f && press == held && !jumped) return;

            float dt = Time.unscaledDeltaTime;
            Vector2 old = mouse.position.ReadValue();
            Vector2 pos = old + move * (ScreensPerSecond * Screen.height * dt);
            if (jumped) pos = target;
            pos = new Vector2(Mathf.Clamp(pos.x, 0f, Screen.width), Mathf.Clamp(pos.y, 0f, Screen.height));
            if (jumped || move != Vector2.zero) mouse.WarpCursorPosition(pos);
            var state = new MouseState { position = pos, delta = pos - old, scroll = new Vector2(0f, scroll * ScrollPerSecond * dt) };
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, press));
            held = press;
        }

        private bool Jump(Gamepad pad, Keyboard keys, Vector2 from, out Vector2 to)
        {
            to = from;
            Vector2 way = pad != null ? pad.dpad.ReadValue() : Vector2.zero;
            if (way == Vector2.zero && keys != null)
            {
                way.y = (keys.upArrowKey.isPressed ? 1f : 0f) - (keys.downArrowKey.isPressed ? 1f : 0f);
                if (way.y == 0f && !MenuNavigation.Typing && !MenuNavigation.KeepSideKeys)
                    way.x = (keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.leftArrowKey.isPressed ? 1f : 0f);
            }
            way = way.y != 0f ? new Vector2(0f, Mathf.Sign(way.y)) : way.x != 0f ? new Vector2(Mathf.Sign(way.x), 0f) : Vector2.zero;
            bool first = way != stepping;
            stepping = way;
            if (way == Vector2.zero || (!first && Time.unscaledTime < nextStep)) return false;
            nextStep = Time.unscaledTime + (first ? RepeatAfter : RepeatEvery);
            if (!MenuNavigation.Step(from, way, out to)) return false;
            EventSystem.current.SetSelectedGameObject(null); // only the button under the pointer is lit
            return true;
        }

        private static bool AnyButton(Gamepad pad)
        {
            foreach (var control in pad.allControls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b.wasPressedThisFrame) return true;
            return false;
        }
    }
}
