using UnityEngine.InputSystem;

namespace LastEmber.Player
{
    /// <summary>
    /// All gameplay input actions (new Input System). Keyboard/mouse bindings plus gamepad, so a controller works later.
    /// </summary>
    public class PlayerControls
    {
        public readonly InputActionMap Map;
        public readonly InputAction Move, Look, Sprint, Crouch, Jump, Interact, Use, Aim,
            Dismantle, Inventory, Crafting, TechnologyTree, Skills, Build, Menu, View, Command, Call, Scroll, Slot1, Slot2, Slot3, Slot4, Slot5, Slot6;

        public PlayerControls()
        {
            Map = new InputActionMap("Gameplay");

            Move = Map.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddBinding("<Gamepad>/leftStick");

            Look = Map.AddAction("Look", InputActionType.Value);
            Look.AddBinding("<Mouse>/delta");
            Look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=20,y=20)");

            Sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            Crouch = Button("Crouch", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            Jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Interact = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonWest");
            Use = Button("Use", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            Aim = Button("Aim", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            Dismantle = Button("Dismantle", "<Keyboard>/x", "<Gamepad>/dpad/up");
            Inventory = Button("Inventory", "<Keyboard>/tab", "<Gamepad>/select");
            Crafting = Button("Crafting", "<Keyboard>/c", "<Gamepad>/buttonNorth");
            TechnologyTree = Button("TechnologyTree", "<Keyboard>/t", "<Gamepad>/dpad/left");
            Skills = Button("Skills", "<Keyboard>/k", "<Gamepad>/dpad/right");
            Build = Button("Build", "<Keyboard>/b", "<Gamepad>/dpad/down");
            Menu = Button("Menu", "<Keyboard>/escape", "<Gamepad>/start");
            View = Button("View", "<Keyboard>/v", "<Gamepad>/rightStickPress");
            Command = Button("Command", "<Keyboard>/g", null); // the tamed wolf: attack what you look at, or come off it
            Call = Button("Call", "<Keyboard>/h", null); // shout to the others; with Shift, whistle (#97)
            Scroll = Map.AddAction("Scroll", InputActionType.Value);
            Scroll.AddBinding("<Mouse>/scroll/y");
            // Bumpers cycle the hotbar and rotate a building.
            Scroll.AddCompositeBinding("1DAxis").With("Positive", "<Gamepad>/leftShoulder").With("Negative", "<Gamepad>/rightShoulder");
            Slot1 = Button("Slot1", "<Keyboard>/1", null);
            Slot2 = Button("Slot2", "<Keyboard>/2", null);
            Slot3 = Button("Slot3", "<Keyboard>/3", null);
            Slot4 = Button("Slot4", "<Keyboard>/4", null);
            Slot5 = Button("Slot5", "<Keyboard>/5", null);
            Slot6 = Button("Slot6", "<Keyboard>/6", null);
        }

        private InputAction Button(string name, string key, string pad)
        {
            var a = Map.AddAction(name, InputActionType.Button);
            a.AddBinding(key);
            if (!string.IsNullOrEmpty(pad)) a.AddBinding(pad);
            return a;
        }

        public void Enable() => Map.Enable();
        public void Disable() => Map.Disable();
    }
}
