using System;
using System.Collections;
using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.Player
{
    /// <summary>
    /// A swap as it looks: two people step up to each other, shake hands, and hand their things over, out of one bag,
    /// from palm to palm, into the other. The movement is in the clips (Blender/tools/human_trade_anim.py); this keeps the two
    /// bodies in time and brings the palms together. Only a show: the things have already changed owners. Every computer plays its own.
    /// In your own trade the camera leaves your eyes and watches the two of you from the side; E lets go.
    /// </summary>
    [DefaultExecutionOrder(30)] // after TradeBody has turned the head, before the view is placed
    public class TradeShow : MonoBehaviour
    {
        public class Side
        {
            public Transform Root;
            public CharacterModel Model;
            /// <summary>Set when this is the player at this computer.</summary>
            public PlayerContext Me;
            public List<(ItemDefinition item, int count)> Gives = new List<(ItemDefinition, int)>();
            public bool Wolf;

            internal TradeBody Body;
            internal CharacterHands Hands;
            internal Vector3 Ahead, Right; // towards the other one, and their own right
        }

        private class Thing
        {
            public Transform Root;
            public TradeBody From, To;
            public bool Upright;
            public float Half;      // of its thickness: how far its middle is from the palm
            public float Passed;    // 0 with the giver .. 1 with the receiver
            public float Size;      // 0 in the bag .. 1
            public Vector3 Scale;
            public Vector3 Middle;  // of the mesh, in the root's space
            public Quaternion Turn; // long side ahead (or up), thin side up
        }

        private const float LongFrom = 0.6f, BiggestSmall = 0.42f, MaxUneven = 0.45f, TooFar = 2.5f, StepSpeed = 0.55f;
        // moments of the clips, in their frames (see the script that makes them)
        private const float ShakeFrames = 50f, SwapFrames = 66f, WolfFrames = 57f;

        private Action pose; // brings the palms together after the clips have moved the arms

        private Side a, b;
        private readonly List<Thing> things = new List<Thing>();
        private TribeSettings s;
        private bool skip;

        // your own trade, seen from the side
        private const float GlideSeconds = 0.8f, BackSeconds = 0.6f, FrameSmoothing = 2.2f;
        private float glide, sideways = 1f;      // 0 your eyes .. 1 the side view; which side
        private Vector3 frame = new Vector3(2.3f, 0.35f, 28f), wanted; // how far away, how much higher than the hands, turned towards the other's face
        private Vector3 lookAt;
        private Vector3? subject; // what the camera shows; null = their hands

        // ---------- Starting ----------

        /// <summary>How long it takes, so people know how long to stand there.</summary>
        public static float Seconds(TribeSettings s, int aGives, int bGives, bool wolf)
        {
            int rounds = Mathf.Min(s.showsThings, Mathf.Max(aGives, bGives));
            return s.meetSeconds + s.shakeSeconds + rounds * s.handSeconds + (wolf ? s.wolfSeconds : 0f) + s.nodSeconds;
        }

        public static TradeShow Play(Side a, Side b)
        {
            var s = TribeSettings.Instance;
            if (!Fits(a) || !Fits(b)) return null;
            var eye = PlayerContext.Local != null ? PlayerContext.Local.transform.position : a.Root.position;
            if ((a.Root.position - eye).sqrMagnitude > s.showWithin * s.showWithin) return null;
            var show = new GameObject("TradeShow").AddComponent<TradeShow>();
            show.a = a; show.b = b; show.s = s;
            show.StartCoroutine(show.Run());
            return show;
        }

        private static bool Fits(Side x)
        {
            if (x.Root == null || x.Model == null || x.Model.TryGetComponent<TradeBody>(out _)) return false;
            if (x.Me == null) return x.Model.gameObject.activeInHierarchy;
            return !x.Me.Brewing && !x.Me.Vitals.IsDead && !x.Me.Vitals.Seated && !x.Me.Asleep && !x.Me.Motor.IsSwimming;
        }

        private void Setup(Side x)
        {
            x.Body = x.Model.gameObject.AddComponent<TradeBody>();
            if (x.Me == null) return;
            x.Me.Brewing = true;
            GameEvents.OnPlayerDamaged += Hurt;
        }

        /// <summary>Face to face: the hands are free.</summary>
        private static void FreeHands(Side x)
        {
            if (x.Model.TryGetComponent(out x.Hands)) x.Hands.Free = true;
        }

        /// <summary>Hit by something: back in your own eyes at once. Hunger, thirst, cold and poison gnaw all the time and stop nothing.</summary>
        private void Hurt(float amount, DamageType type)
        {
            if (type != DamageType.Starvation && type != DamageType.Dehydration && type != DamageType.Cold && type != DamageType.Poison) Destroy(gameObject);
        }

        private Side Mine => a.Me != null ? a : b.Me != null ? b : null;

        private bool Broken => a.Root == null || b.Root == null || a.Body == null || b.Body == null || !a.Root.gameObject.activeInHierarchy || !b.Root.gameObject.activeInHierarchy;

        private float Apart
        {
            get { Vector3 d = b.Root.position - a.Root.position; d.y = 0f; return d.magnitude; }
        }

        // ---------- The run ----------

        private IEnumerator Run()
        {
            Setup(a);
            Setup(b);
            var me = Mine;
            wanted = frame;
            if (!Over() && me != null)
            {
                // the side with more room; the same on both: you stand on the left
                float right = Room(1f), leftSide = Room(-1f);
                sideways = leftSide > right + 0.2f ? -1f : 1f;
                lookAt = Middle;
            }

            // step up to each other
            float left = s.meetSeconds;
            while (!Over() && left > 0f && !(Apart < s.meetDistance + 0.12f && (me == null || Facing(me) > 0.97f)))
            {
                left -= Time.deltaTime;
                Eyes();
                if (me != null) me.Me.Motor.Guided = Apart > s.meetDistance + 0.06f ? me.Ahead * StepSpeed : Vector3.zero;
                yield return null;
            }
            if (me != null) me.Me.Motor.Guided = Vector3.zero;
            if (!Over()) { FreeHands(a); FreeHands(b); }

            if ((a.Gives.Count > 0 || a.Wolf) && (b.Gives.Count > 0 || b.Wolf) && Apart < s.shakeWithin && Uneven < MaxUneven) yield return Shake();
            int rounds = Mathf.Min(s.showsThings, Mathf.Max(a.Gives.Count, b.Gives.Count));
            for (int i = 0; i < rounds; i++) yield return HandOver(i);
            if (a.Wolf || b.Wolf) yield return PointAtWolf();
            yield return Nod();
            skip = true; // the arms are their own again while the view goes back to your eyes
            foreach (var x in new[] { a, b }) if (x.Body != null) x.Body.Release();
            while (me != null && glide > 0f) yield return null;
            Destroy(gameObject);
        }

        /// <summary>One stands higher than the other, on a rock or a slope: too much and no hands meet.</summary>
        private float Uneven => Mathf.Abs(a.Body.Chest.y - b.Body.Chest.y);

        private float Facing(Side x) => Vector3.Dot(x.Root.forward, x.Ahead);

        /// <summary>Stop: skipped, one of them is gone or has walked off.</summary>
        private bool Over()
        {
            if (Broken) skip = true;
            if (skip) return true;
            Vector3 ahead = b.Root.position - a.Root.position;
            ahead.y = 0f;
            if (together && ahead.magnitude > TooFar) { skip = true; return true; }
            ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : a.Root.forward;
            a.Ahead = ahead; b.Ahead = -ahead;
            a.Right = Vector3.Cross(Vector3.up, ahead); b.Right = -a.Right;
            return false;
        }

        private bool together; // walking off from here on ends it

        private IEnumerator Phase(float seconds, Action<float> step)
        {
            together = true;
            for (float t = 0f; t < 1f && !Over(); t += Time.deltaTime / Mathf.Max(0.05f, seconds))
            {
                step(t);
                yield return null;
            }
            if (!Over()) step(1f);
        }

        private static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        private Vector3 Middle => (a.Body.Chest + b.Body.Chest) * 0.5f - Vector3.up * 0.2f;

        /// <summary>They look at each other, or both at the same thing.</summary>
        private void Eyes(Vector3? on = null)
        {
            a.Body.LookAt = on ?? b.Body.Face;
            b.Body.LookAt = on ?? a.Body.Face;
        }

        // ---------- The handshake ----------

        private IEnumerator Shake()
        {
            bool met = false;
            yield return Phase(s.shakeSeconds, t =>
            {
                float f = t * ShakeFrames;
                a.Body.Show("TradeShake", t);
                b.Body.Show("TradeShake", t);
                pose = () => Clasp(f);
                Eyes(f < 28f ? Middle : (Vector3?)null); // business: the hand first, then a short look
                wanted = new Vector3(1.6f, 0.16f, 14f);
                if (met || f < 16f) return;
                met = true;
                PlayerAudio.PlayNamedAt("clasp", Middle, 0.8f, 18f);
                if (Mine != null) Mine.Me.Look.Shake(0.02f);
            });
            pose = null;
        }

        /// <summary>The right palms meet halfway between where the two clips have them.</summary>
        private void Clasp(float f)
        {
            float near = Ease(9f, 16f, f) * (1f - Ease(34f, 41f, f));
            Vector3 pa = a.Body.Palm(false, out var fa), pb = b.Body.Palm(false, out var fb), meet = (pa + pb) * 0.5f;
            a.Body.Reach(false, Vector3.Lerp(pa, meet, near), fa);
            b.Body.Reach(false, Vector3.Lerp(pb, meet, near), fb);
        }

        // ---------- Handing over ----------

        /// <summary>The next thing of each: out of the giver's bag, onto the other one's open palm, into their bag. Both at once, side by side.</summary>
        private IEnumerator HandOver(int round)
        {
            var fromA = Make(a, b, round);
            var fromB = Make(b, a, round);
            bool passed = false;
            if (fromA != null || fromB != null)
                yield return Phase(s.handSeconds, t =>
                {
                    float f = t * SwapFrames;
                    a.Body.Show(fromA == null ? "TradeTake" : fromB == null ? "TradeGive" : "TradeSwap", t);
                    b.Body.Show(fromB == null ? "TradeTake" : fromA == null ? "TradeGive" : "TradeSwap", t);
                    pose = () =>
                    {
                        if (fromA != null) Pass(a, b, fromA, f);
                        if (fromB != null) Pass(b, a, fromB, f);
                    };
                    Eyes(Middle);
                    wanted = new Vector3(1.4f, 0.3f, round % 2 == 0 ? 24f : -6f);
                    if (passed || f < 30f) return;
                    passed = true;
                    PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, Middle, 0.6f);
                });
            pose = null;
            foreach (var x in new[] { fromA, fromB })
            {
                if (x == null) continue;
                things.Remove(x);
                if (x.Root != null) Destroy(x.Root.gameObject);
            }
        }

        private static void Pass(Side giver, Side taker, Thing thing, float f)
        {
            thing.Passed = Ease(29f, 32f, f);
            thing.Size = Ease(10f, 15f, f) * (1f - Ease(51f, 55f, f));
            float near = Ease(18f, 27f, f) * (1f - Ease(33f, 41f, f));
            Vector3 g = giver.Body.Palm(false, out var gf), t = taker.Body.Palm(true, out var tf), meet = (g + t) * 0.5f;
            if (!thing.Upright)
            {
                giver.Body.Reach(false, Vector3.Lerp(g, meet + Vector3.up * thing.Half, near), gf);
                taker.Body.Reach(true, Vector3.Lerp(t, meet - Vector3.up * thing.Half, near), tf);
                return;
            }
            // a long one is held upright in the fist, and taken a little lower on the shaft
            float gives = Ease(12f, 20f, f) * (1f - Ease(32f, 36f, f)), takes = Ease(21f, 28f, f) * (1f - Ease(50f, 57f, f));
            giver.Body.Reach(false, Vector3.Lerp(g, meet + Vector3.up * 0.09f, near), Quaternion.Slerp(gf, Quaternion.LookRotation(giver.Ahead, Vector3.up), gives), 0.45f * gives);
            taker.Body.Reach(true, Vector3.Lerp(t, meet - Vector3.up * 0.07f, near), Quaternion.Slerp(tf, Quaternion.LookRotation(taker.Ahead, Vector3.up), takes), 0.9f * Ease(28f, 31f, f) * takes);
        }

        private Thing Make(Side giver, Side taker, int round)
        {
            if (round >= giver.Gives.Count || giver.Gives[round].item == null || giver.Gives[round].item.worldPrefab == null) return null;
            var (item, count) = giver.Gives[round];
            var root = new GameObject("Traded_" + item.id).transform;
            root.SetParent(transform, false);
            var turned = new GameObject("Turned").transform; // the way it is held: tells which end is up
            turned.SetParent(root, false);
            var one = Instantiate(item.worldPrefab, turned);
            CraftVisual.Strip(one);
            one.transform.localPosition = Vector3.zero;
            one.transform.localRotation = Quaternion.Euler(item.heldEuler);
            foreach (var r in one.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            if (!HeldItemPose.TryLocalBounds(one.transform, turned, out var box)) box = new Bounds(Vector3.zero, Vector3.one * 0.1f);

            var thing = new Thing { Root = root, From = giver.Body, To = taker.Body };
            int big = Largest(box.size), thin = Smallest(box.size, big);
            float length = box.size[big];
            thing.Upright = length >= LongFrom || item.grip != HandGrip.Fist;
            float scale = thing.Upright ? 1f : Mathf.Min(1f, BiggestSmall / Mathf.Max(0.01f, length));
            Vector3 axis = Axis(big), flat = Axis(thin);
            if (Vector3.Dot(axis, new Vector3(0f, 1f, 1f)) < 0f) axis = -axis; // the end that is held up or ahead stays so
            thing.Turn = Quaternion.Inverse(thing.Upright ? Quaternion.LookRotation(flat, axis) : Quaternion.LookRotation(axis, flat));
            thing.Middle = box.center;
            thing.Scale = Vector3.one * scale;
            thing.Half = thing.Upright ? 0.012f : Mathf.Min(box.size[thin] * scale * 0.5f, 0.09f);
            // a few of a small thing lie on the palm together
            int copies = thing.Upright || length * scale > 0.16f ? 1 : Mathf.Clamp(count, 1, 3);
            for (int i = 1; i < copies; i++)
            {
                var more = Instantiate(one, turned);
                CraftVisual.Strip(more); // the first one still has its colliders in this frame
                Vector3 side = Axis(3 - big - thin) * (box.size[3 - big - thin] * (i == 1 ? 0.75f : -0.75f)) + axis * (box.size[big] * 0.15f * i);
                foreach (var r in more.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
                more.transform.localPosition = side;
                more.transform.localRotation = Quaternion.AngleAxis(37f * i, flat) * one.transform.localRotation;
            }
            root.localScale = Vector3.zero;
            things.Add(thing);
            return thing;
        }

        private static int Largest(Vector3 v) => v.x >= v.y && v.x >= v.z ? 0 : v.y >= v.z ? 1 : 2;
        private static int Smallest(Vector3 v, int not)
        {
            int one = (not + 1) % 3, two = (not + 2) % 3;
            return v[one] <= v[two] ? one : two;
        }
        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        private void LateUpdate()
        {
            Film();
            foreach (var x in things) if (x.Root != null) x.Root.gameObject.SetActive(!skip);
            if (skip || Broken) return;
            pose?.Invoke();
            foreach (var x in things)
            {
                if (x.Root == null) continue;
                Vector3 from = x.From.Palm(false, out var gf), to = x.To.Palm(true, out var tf);
                Vector3 fromFaces = TradeBody.Out(false, gf), toFaces = TradeBody.Out(true, tf);
                from += fromFaces * x.Half;
                to += toFaces * x.Half;
                Quaternion held, taken;
                if (x.Upright)
                {
                    to += tf * Vector3.up * 0.16f; // the same place on the shaft, though the hand is lower
                    held = Quaternion.LookRotation(gf * Vector3.forward, gf * Vector3.up);
                    taken = Quaternion.LookRotation(-(tf * Vector3.forward), tf * Vector3.up);
                }
                else
                {
                    held = Quaternion.LookRotation(gf * Vector3.forward, -fromFaces);
                    taken = Quaternion.LookRotation(-(tf * Vector3.forward), toFaces);
                }
                var turn = Quaternion.Slerp(held, taken, x.Passed) * x.Turn;
                x.Root.localScale = x.Scale * x.Size;
                x.Root.rotation = turn;
                x.Root.position = Vector3.Lerp(from, to, x.Passed) - turn * Vector3.Scale(x.Middle, x.Root.localScale);
            }
        }

        // ---------- The wolf, and the nod ----------

        /// <summary>The one who gave it opens an arm towards it, and both look at it.</summary>
        private IEnumerator PointAtWolf()
        {
            var wolf = CompanionBrain.Closest(c => true, Middle, 12f);
            if (wolf == null) yield break;
            yield return Phase(s.wolfSeconds, t =>
            {
                if (wolf == null) return;
                float f = t * WolfFrames;
                Vector3 at = wolf.transform.position + Vector3.up * 0.5f;
                foreach (var x in new[] { a, b }) if (x.Wolf) x.Body.Show("TradeWolf", t);
                pose = () =>
                {
                    float up = Ease(9f, 18f, f) * (1f - Ease(38f, 48f, f));
                    foreach (var x in new[] { a, b })
                    {
                        if (!x.Wolf) continue;
                        Vector3 from = x.Body.Chest + x.Right * 0.18f, dir = (at - from).normalized;
                        if (Vector3.Dot(dir, x.Ahead) < 0f) dir = (dir + x.Ahead * 1.2f).normalized; // no arm bends backwards
                        Vector3 palm = x.Body.Palm(false, out var frame);
                        x.Body.Reach(false, Vector3.Lerp(palm, from + dir * 0.5f, up), Quaternion.Slerp(frame, Quaternion.LookRotation(dir, Vector3.Cross(Vector3.up, dir)), up));
                    }
                };
                Eyes(f < 38f ? at : (Vector3?)null);
                subject = Vector3.Lerp(Middle, at, 0.4f); // the two of them and the wolf in one picture
                wanted = new Vector3(2.4f + 0.5f * Vector3.Distance(Middle, at), 0.7f, 10f);
            });
            pose = null;
            subject = null;
        }

        /// <summary>Done: a short nod.</summary>
        private IEnumerator Nod()
        {
            yield return Phase(s.nodSeconds, t =>
            {
                a.Body.Show("TradeNod", t);
                b.Body.Show("TradeNod", t);
                Eyes();
                wanted = new Vector3(1.9f, 0.25f, 24f);
            });
        }

        // ---------- Your own trade, from the side ----------

        private Vector3 From(Vector3 f, float side)
        {
            var me = Mine;
            return Quaternion.AngleAxis(-f.z * side, Vector3.up) * (me.Right * side) * f.x + Vector3.up * f.y;
        }

        private float Room(float side)
        {
            Vector3 at = Middle, to = at + From(frame, side);
            return (Mine.Me.View.Clear(at, to, Other.Root) - at).magnitude;
        }

        private Side Other => Mine == a ? b : a;

        private void Update()
        {
            var me = Mine;
            if (me == null || me.Me == null) return;
            if (me.Me.Controls.Interact.WasPressedThisFrame()) skip = true;
            glide = Mathf.MoveTowards(glide, skip ? 0f : 1f, Time.deltaTime / (skip ? BackSeconds : GlideSeconds));
            if (skip || Broken) return;
            // the view comes back to the other one's face
            Vector3 to = Other.Body.Face - me.Me.Camera.transform.parent.position, flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude < 0.01f) return;
            float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
            me.Root.rotation = Quaternion.Slerp(me.Root.rotation, Quaternion.LookRotation(flat), k);
            me.Me.Look.Pitch = Mathf.Lerp(me.Me.Look.Pitch, Mathf.Clamp(-Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -30f, 42f), k);
        }

        /// <summary>The camera's place for this frame: it drifts closer to the hands and out again as the trade goes on.</summary>
        private void Film()
        {
            var me = Mine;
            if (me == null || me.Me == null) return;
            if (!Broken)
            {
                float k = 1f - Mathf.Exp(-FrameSmoothing * Time.deltaTime);
                frame = Vector3.Lerp(frame, wanted, k);
                lookAt = Vector3.Lerp(lookAt, (subject ?? Middle) + Vector3.up * 0.05f * frame.x, k * 2f);
                shotFrom = me.Me.View.Clear(lookAt, lookAt + From(frame, sideways), Other.Root);
            }
            me.Me.View.Shoot(shotFrom, lookAt, Mathf.SmoothStep(0f, 1f, glide));
        }

        private Vector3 shotFrom;

        private void OnDestroy()
        {
            GameEvents.OnPlayerDamaged -= Hurt;
            foreach (var x in new[] { a, b })
            {
                if (x == null) continue;
                if (x.Hands != null) x.Hands.Free = false;
                if (x.Me != null)
                {
                    x.Me.Brewing = false;
                    x.Me.Motor.Guided = Vector3.zero;
                    x.Me.View.Shoot(shotFrom, lookAt, 0f);
                    if (x.Body != null) Destroy(x.Body); // your own arms are back at once
                }
                else if (x.Body != null) x.Body.Release();
            }
        }
    }
}
