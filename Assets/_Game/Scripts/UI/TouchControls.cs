using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Crafting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>The controls on a phone or tablet: a walking stick under the left thumb, dragging to look, and buttons.
    /// They work a virtual gamepad and keyboard, so the game itself reads the same actions as everywhere else.</summary>
    public class TouchControls : MonoBehaviour
    {
        private const float StickRadius = 110f, RunAt = 1.35f, StickZone = 0.38f;
        private static readonly Color Idle = new Color(0.05f, 0.045f, 0.04f, 0.42f), Lit = new Color(1f, 0.55f, 0.2f, 0.6f);
        private static readonly Color Off = new Color(1f, 1f, 1f, 0.16f);

        private class Entry { public TouchButton Button; public Image Disc; public Key Key; }

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Key> keys = new List<Key>();
        private Gamepad pad;
        private Keyboard board;
        private GamepadState padSent;
        private readonly HashSet<Key> keysSent = new HashSet<Key>();
        private RectTransform play, knob, ring;
        private TouchButton stick, use, aim, turn, apart, call, wolf, close;
        private Vector2 stickStart, stickValue;
        private bool running, useWasDown;
        private int slot = -1;
        private float nextWolfCheck;
        private BuildMode build;
        private Dismantler dismantler;

        /// <summary>The playing buttons go under the panels; the close button is made after them, on top.</summary>
        public static TouchControls Create(Transform parent)
        {
            var root = UIFactory.Rect("TouchControls", parent).Stretch();
            var t = root.gameObject.AddComponent<TouchControls>();
            t.play = root;
            t.Build();
            return t;
        }

        public void CreateClose(Transform parent)
        {
            close = Round(parent, "touch.close", Key.Escape, Vector2.one, new Vector2(-75f, -75f), 110f);
            close.gameObject.SetActive(false);
        }

        private void Build()
        {
            var look = Area("Look", play, Vector2.zero, Vector2.one);
            look.Dragged = Turn;
            stick = Area("Stick", play, Vector2.zero, new Vector2(StickZone, 0.7f));
            stick.Pressed = e => { stickStart = Local(e); stickValue = Vector2.zero; running = false; };
            stick.Dragged = e =>
            {
                Vector2 v = (Local(e) - stickStart) / StickRadius;
                running = v.magnitude > RunAt && v.y > 0f;
                stickValue = Vector2.ClampMagnitude(v, 1f);
            };
            ring = UIFactory.Image("Ring", play, new Color(1f, 1f, 1f, 0.35f), UIFactory.Ring).rectTransform;
            ring.Anchor(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (StickRadius * 2f));
            knob = UIFactory.Image("Knob", play, Color.white, UIFactory.Circle).rectTransform;
            knob.Anchor(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 90f);

            var corner = new Vector2(1f, 0f);
            use = Round(play, "touch.use", Key.None, corner, new Vector2(-140f, 250f), 180f);
            aim = Round(play, "touch.aim", Key.None, corner, new Vector2(-320f, 205f), 140f);
            Round(play, "touch.act", Key.E, corner, new Vector2(-305f, 375f), 155f);
            Round(play, "touch.jump", Key.Space, corner, new Vector2(-130f, 430f), 135f);
            var sneak = Round(play, "touch.sneak", Key.LeftCtrl, corner, new Vector2(-475f, 210f), 125f);
            aim.Latches = sneak.Latches = true;
            turn = Round(play, "touch.turn", Key.None, corner, new Vector2(-465f, 370f), 125f);
            apart = Round(play, "touch.apart", Key.X, corner, new Vector2(-465f, 370f), 125f);
            call = Round(play, "touch.call", Key.H, corner, new Vector2(-250f, 540f), 110f);
            wolf = Round(play, "touch.wolf", Key.G, corner, new Vector2(-110f, 575f), 110f);

            string[] names = { "touch.menu", "touch.bag", "touch.craft", "touch.tree", "touch.skills", "touch.view" };
            Key[] menu = { Key.Escape, Key.Tab, Key.C, Key.T, Key.K, Key.V };
            for (int i = 0; i < names.Length; i++)
                Round(play, names[i], menu[i], Vector2.one, new Vector2(-70f - i * 112f, -65f), 104f);

            // the hotbar itself: a tap takes that box in the hand
            for (int i = 0; i < Inventory.HotbarSize; i++)
            {
                var tap = Area("Slot" + i, play, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                ((RectTransform)tap.transform).Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), HUD.SlotCentre(i), HUD.SlotTapSize);
                entries.Add(new Entry { Button = tap, Key = Key.Digit1 + i });
            }
        }

        private static TouchButton Area(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var image = UIFactory.Image(name, parent, Color.clear);
            image.raycastTarget = true;
            image.rectTransform.Anchor(min, max, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return image.gameObject.AddComponent<TouchButton>();
        }

        private TouchButton Round(Transform parent, string text, Key key, Vector2 anchor, Vector2 centre, float size)
        {
            var disc = UIFactory.Image(text, parent, Idle, UIFactory.Circle);
            disc.raycastTarget = true;
            disc.rectTransform.Anchor(anchor, anchor, new Vector2(0.5f, 0.5f), centre, Vector2.one * size);
            UIFactory.Image("Edge", disc.transform, Off, UIFactory.Ring).rectTransform.Stretch();
            UIFactory.Text("Label", disc.transform, Loc.Get(text), size > 120f ? 26f : 21f, UIFactory.Ink).rectTransform.Stretch();
            var b = disc.gameObject.AddComponent<TouchButton>();
            b.Dragged = Turn; // a thumb that holds a button can still turn the view
            entries.Add(new Entry { Button = b, Disc = disc, Key = key });
            return b;
        }

        private static void Turn(PointerEventData e) => PlayerLook.Drag += e.delta * (LookUnits / Mathf.Max(1, Screen.height));

        /// <summary>A drag as tall as the screen turns as much as this many mouse counts.</summary>
        private const float LookUnits = 1100f;

        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(play, e.position, null, out var p);
            return p - play.rect.min;
        }

        /// <param name="playing">Nothing covers the world.</param>
        /// <param name="closable">A panel is open that may be closed.</param>
        public void Tick(PlayerContext ctx, bool playing, bool closable)
        {
            bool touch = Loc.UsingTouch && !Loc.UsingGamepad;
            Show(play, touch && playing);
            Show(close, touch && closable);
            if (pad == null)
            {
                if (!touch) return;
                pad = GamepadCursor.TouchPad = InputSystem.AddDevice<Gamepad>("TouchPad");
                board = InputSystem.AddDevice<Keyboard>("TouchKeys");
            }
            if (build == null) build = ctx.GetComponent<BuildMode>();
            if (dismantler == null) dismantler = ctx.GetComponent<Dismantler>();

            bool building = build != null && build.Active;
            Show(turn, building);
            Show(apart, !building && dismantler != null && dismantler.Prompt != null);
            if (Time.unscaledTime >= nextWolfCheck)
            {
                nextWolfCheck = Time.unscaledTime + 1f;
                Show(wolf, CompanionOrders.Mine != null);
                Show(call, Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening);
            }

            // A tap on AIM stays on until the throw, another item, or a building to place.
            if (building || useWasDown && !use.Held || slot != ctx.Equipment.SelectedSlot) aim.Unlatch();
            useWasDown = use.Held;
            slot = ctx.Equipment.SelectedSlot;

            Show(ring, stick.Held);
            Show(knob, stick.Held);
            ring.anchoredPosition = stickStart;
            knob.anchoredPosition = stickStart + stickValue * StickRadius;
            Send();
        }

        private void Send()
        {
            var state = new GamepadState
            {
                leftStick = stick.Held ? stickValue : Vector2.zero,
                rightTrigger = use.Down ? 1f : 0f,
                leftTrigger = aim.Down ? 1f : 0f,
            }.WithButton(GamepadButton.LeftShoulder, turn.Down);
            if (state.leftStick != padSent.leftStick || state.rightTrigger != padSent.rightTrigger
                || state.leftTrigger != padSent.leftTrigger || state.buttons != padSent.buttons)
                InputSystem.QueueStateEvent(pad, padSent = state);

            keys.Clear();
            if (stick.Held && running) keys.Add(Key.LeftShift);
            foreach (var e in entries)
            {
                if (e.Key != Key.None && e.Button.Down) keys.Add(e.Key);
                if (e.Disc != null) e.Disc.color = e.Button.Down ? Lit : Idle;
            }
            if (keysSent.SetEquals(keys)) return;
            keysSent.Clear();
            keysSent.UnionWith(keys);
            InputSystem.QueueStateEvent(board, new KeyboardState(keys.ToArray()));
        }

        private static void Show(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }

        private void OnDestroy()
        {
            if (pad == null) return;
            GamepadCursor.TouchPad = null;
            InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(board);
        }
    }
}
