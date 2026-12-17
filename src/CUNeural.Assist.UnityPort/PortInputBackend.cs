// CUNeural_Assist — mobile-port input backend.
// Uses the port's own virtual input layer (HGInput.SetVirtualKey / SetVirtualMousePosition),
// which the touch controls also use. Rules (docs/phase0-research.md 2.2, docs/input-arbitration.md):
//  - never call HGInput.ReleaseAllVirtualKeys (it would release the player's touch buttons);
//  - only release keys this backend pressed itself;
//  - never press a key that is already held, and never press while a touch control is in use;
//  - after giving the pointer back, mirror the hardware mouse so the player's mouse works at once.
using System.Collections.Generic;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CUNeural.Assist.UnityPort
{
    public sealed class PortInputBackend : IInputBackend
    {
        private const float PointerPassthroughSeconds = 1.6f; // port suppresses the hardware mouse for 1.5 s

        private readonly HashSet<KeyCode> _owned = new HashSet<KeyCode>();
        private readonly HashSet<KeyCode> _desired = new HashSet<KeyCode>();
        private readonly List<KeyCode> _scratch = new List<KeyCode>(8);
        private readonly List<RaycastResult> _raycasts = new List<RaycastResult>(16);
        private readonly KeyCode[] _pos = new KeyCode[InputChannels.Count];
        private readonly KeyCode[] _neg = new KeyCode[InputChannels.Count];

        private bool _ownsPointer;
        private double _passthroughUntil = double.NegativeInfinity;
        private Vector3 _lastHardwareMouse;
        private bool _mouseActiveThisFrame;
        private int _lastTouchCount;

        public int OwnedKeyCount => _owned.Count;
        public bool OwnsPointer => _ownsPointer;
        /// <summary>Keys handed over to the player's touch control instead of being released.</summary>
        public int HandOvers { get; private set; }

        /// <summary>Refresh channel → key mapping from the player's current key binds.</summary>
        public void RefreshBinds()
        {
            _pos[(int)InputChannel.MoveX] = KeyBinds.GetBind("right");
            _neg[(int)InputChannel.MoveX] = KeyBinds.GetBind("left");
            _pos[(int)InputChannel.MoveY] = KeyBinds.GetBind("up");
            _neg[(int)InputChannel.MoveY] = KeyBinds.GetBind("down");
            _pos[(int)InputChannel.Jump] = KeyBinds.GetBind("jump");
            _pos[(int)InputChannel.Use] = KeyBinds.GetBind("attack");
            _pos[(int)InputChannel.Interact] = KeyBinds.GetBind("iteminteract");
            _pos[(int)InputChannel.SwitchHand] = KeyBinds.GetBind("switchhands");
            _pos[(int)InputChannel.Ragdoll] = KeyBinds.GetBind("ragdoll");
        }

        /// <summary>
        /// Which channels is the player touching right now? Call before arbitration, after
        /// <see cref="RefreshBinds"/>. Virtual keys held by someone other than this backend count as player input.
        /// </summary>
        public void ProbePlayer(PlayerActivity a)
        {
            a.Clear();
            for (int i = 0; i < InputChannels.Count; i++)
            {
                var c = (InputChannel)i;
                if (InputChannels.IsPointer(c)) continue;
                a[c] = PlayerHolds(_pos[i]) || PlayerHolds(_neg[i]);
            }
            if (HGInput.useMoveAxis)
            {
                a[InputChannel.MoveX] = true;
                a[InputChannel.MoveY] = true;
            }

            // Pointer: real mouse moved, or any touch (touches drive the virtual pointer).
            Vector3 mouse = Input.mousePosition;
            bool mouseMoved = Input.mousePresent && (mouse - _lastHardwareMouse).sqrMagnitude > 2.25f;
            _lastHardwareMouse = mouse;
            _mouseActiveThisFrame = mouseMoved || Input.GetMouseButton(0) || Input.GetMouseButton(1);
            int touches = Input.touchCount;
            if (mouseMoved || touches > 0) a[InputChannel.Aim] = true;

            // A new finger is a sudden expression of intent: yield every channel.
            bool newTouch = false;
            for (int i = 0; i < touches; i++)
                if (Input.GetTouch(i).phase == TouchPhase.Began) { newTouch = true; break; }
            if (newTouch || touches > _lastTouchCount) a.Global = true;
            _lastTouchCount = touches;
        }

        private bool PlayerHolds(KeyCode k)
        {
            if (k == KeyCode.None) return false;
            if (Input.GetKey(k)) return true;                 // hardware key / mouse button
            return !_owned.Contains(k) && HGInput.GetKey(k);  // virtual (touch, controller) held by someone else
        }

        /// <summary>Apply this frame's arbitration result. Inactive channels are released.</summary>
        public void Apply(ChannelOutput[] outputs, double now)
        {
            _desired.Clear();
            for (int i = 0; i < outputs.Length; i++)
            {
                var o = outputs[i];
                var c = (InputChannel)i;
                if (!o.Active || InputChannels.IsPointer(c)) continue;
                if (InputChannels.IsAxis(c))
                {
                    if (o.Value > 0.5f) Want(_pos[i]);
                    else if (o.Value < -0.5f) Want(_neg[i]);
                }
                else if (o.Value > 0.5f)
                {
                    Want(_pos[i]);
                }
            }

            bool touchUiBusy = HGInput.IsUiPointerBlocked || Input.touchCount > 0;

            // release keys no longer wanted
            _scratch.Clear();
            foreach (var k in _owned) if (!_desired.Contains(k)) _scratch.Add(k);
            foreach (var k in _scratch) ReleaseOwned(k, touchUiBusy);

            // reconcile: something else (e.g. HGUnifiedTouchModeManager.ReleaseEverything) released our key
            _scratch.Clear();
            foreach (var k in _owned) if (!HGInput.GetKey(k)) _scratch.Add(k);
            foreach (var k in _scratch) _owned.Remove(k);

            // press newly wanted keys, never over someone else's hold and never during touch-control use
            if (!touchUiBusy)
            {
                foreach (var k in _desired)
                {
                    if (_owned.Contains(k) || HGInput.GetKey(k)) continue;
                    HGInput.SetVirtualKey(k, true);
                    _owned.Add(k);
                }
            }

            ApplyPointer(outputs[(int)InputChannel.Aim], now);
        }

        private void Want(KeyCode k)
        {
            if (k != KeyCode.None) _desired.Add(k);
        }

        private void ApplyPointer(ChannelOutput aim, double now)
        {
            if (aim.Active && aim.Point.IsFinite && Input.touchCount == 0)
            {
                HGInput.SetVirtualMousePosition(new Vector2(aim.Point.X, aim.Point.Y));
                _ownsPointer = true;
                return;
            }
            if (_ownsPointer)
            {
                _ownsPointer = false;
                _passthroughUntil = now + PointerPassthroughSeconds;
                if (Input.mousePresent && Input.touchCount == 0)
                    HGInput.SetVirtualMousePosition(Input.mousePosition);
            }
            // While the port still ignores the hardware mouse, mirror it whenever the player moves it.
            if (now < _passthroughUntil && Input.mousePresent && Input.touchCount == 0)
            {
                if (_mouseActiveThisFrame)
                {
                    HGInput.SetVirtualMousePosition(Input.mousePosition);
                    _passthroughUntil = now + PointerPassthroughSeconds; // each call re-suppresses for 1.5 s
                }
            }
        }

        private void ReleaseOwned(KeyCode k, bool touchUiBusy)
        {
            _owned.Remove(k);
            if (touchUiBusy && TouchButtonHolds(k))
            {
                // The player's touch button pressed the same key while we held it: HGInput keeps one
                // flag per key, so releasing would cancel the player's hold. Hand it over instead.
                HandOvers++;
                return;
            }
            HGInput.SetVirtualKey(k, false);
        }

        /// <summary>Is any current touch over an HGTouchButton bound to <paramref name="k"/>?</summary>
        private bool TouchButtonHolds(KeyCode k)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                var data = new PointerEventData(es) { position = t.position };
                _raycasts.Clear();
                es.RaycastAll(data, _raycasts);
                for (int r = 0; r < _raycasts.Count; r++)
                {
                    var go = _raycasts[r].gameObject;
                    var btn = go != null ? go.GetComponentInParent<HGTouchButton>() : null;
                    if (btn != null && btn.key == k) return true;
                }
            }
            return false;
        }

        /// <summary>Release everything this backend holds (inhibit, focus loss, shutdown).</summary>
        public void ReleaseAll(double now)
        {
            bool touchUiBusy = HGInput.IsUiPointerBlocked || Input.touchCount > 0;
            _scratch.Clear();
            _scratch.AddRange(_owned);
            foreach (var k in _scratch) ReleaseOwned(k, touchUiBusy);
            if (_ownsPointer)
            {
                _ownsPointer = false;
                _passthroughUntil = now + PointerPassthroughSeconds;
            }
        }

        public static Vec2 ScreenMouse() => new Vec2(Input.mousePosition.x, Input.mousePosition.y);
    }
}
