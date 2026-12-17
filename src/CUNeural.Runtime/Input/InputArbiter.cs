using System;
using System.Collections.Generic;
using CUNeural.Runtime.Math;

namespace CUNeural.Runtime.Input
{
    /// <summary>
    /// Central input arbitration. Modules never touch game input directly: they submit
    /// <see cref="InputRequest"/>s, and the arbiter decides, per channel, which (if any) request is
    /// applied this frame.
    ///
    /// Rules:
    /// 1. Global inhibit (pause, menu/chat, death, unreadable state, module error, emergency stop,
    ///    disabled, multiplayer) releases every channel immediately.
    /// 2. A channel the player touches this frame is released in the same frame and stays locked
    ///    for <see cref="PlayerLockoutSeconds"/> after the player's last touch.
    /// 3. Otherwise the request with the lowest <see cref="InputPriority"/> wins; ties go to the
    ///    request submitted first (the module manager ticks modules in a fixed order).
    ///
    /// The arbiter is stateless between frames except for lockout timers and last-frame ownership
    /// (used to count player overrides of assist input).
    /// </summary>
    public sealed class InputArbiter
    {
        private readonly List<InputRequest> _pending = new List<InputRequest>(16);
        private readonly double[] _lockedUntil = new double[InputChannels.Count];
        private readonly ChannelOutput[] _output = new ChannelOutput[InputChannels.Count];
        private readonly string[] _lastOwner = new string[InputChannels.Count];

        public float PlayerLockoutSeconds { get; set; } = 0.5f;

        /// <summary>Raised when the player takes over a channel the assist owned on the previous frame.</summary>
        public event Action<InputChannel, string> PlayerOverrodeAssist;

        /// <summary>Raised when a request is dropped (lost to higher priority, locked or inhibited).</summary>
        public event Action<InputRequest, string> RequestDropped;

        public IReadOnlyList<InputRequest> Pending => _pending;

        public void Submit(InputRequest request)
        {
            if (request.Priority == InputPriority.Player)
                throw new ArgumentException("Player priority is reserved");
            if (InputChannels.IsPointer(request.Channel) && !request.Point.IsFinite)
            {
                RequestDropped?.Invoke(request, "non-finite pointer");
                return;
            }
            if (!MathUtil.IsFinite(request.Value))
            {
                RequestDropped?.Invoke(request, "non-finite value");
                return;
            }
            _pending.Add(request);
        }

        /// <summary>Discard all pending requests from one module (used when a module faults).</summary>
        public void DiscardFrom(string moduleId)
        {
            _pending.RemoveAll(r => r.ModuleId == moduleId);
        }

        internal PlayerActivity CurrentPlayer;
        public bool IsLocked(InputChannel c, double now) => CurrentPlayer?[c] == true || now < _lockedUntil[(int)c];

        /// <summary>Resolve pending requests into channel outputs and clear the pending list.</summary>
        /// <param name="now">Unscaled time in seconds.</param>
        /// <param name="player">Channels the player touched this frame.</param>
        /// <param name="inhibited">True if any global inhibit condition holds.</param>
        public ChannelOutput[] Resolve(double now, PlayerActivity player, bool inhibited)
        {
            for (int i = 0; i < InputChannels.Count; i++)
            {
                var c = (InputChannel)i;
                bool touched = player != null && player[c];
                if (touched)
                {
                    _lockedUntil[i] = now + PlayerLockoutSeconds;
                    if (_lastOwner[i] != null) PlayerOverrodeAssist?.Invoke(c, _lastOwner[i]);
                }
                _output[i] = default;
            }

            if (!inhibited)
            {
                foreach (var r in _pending)
                {
                    int i = (int)r.Channel;
                    if (player?[r.Channel] == true || now < _lockedUntil[i])
                    {
                        RequestDropped?.Invoke(r, "player lockout");
                        continue;
                    }
                    ref ChannelOutput o = ref _output[i];
                    if (!o.Active || r.Priority < o.Priority)
                    {
                        if (o.Active) RequestDropped?.Invoke(ToRequest(r.Channel, o), "lower priority");
                        o.Active = true;
                        o.Value = InputChannels.IsAxis(r.Channel) ? MathUtil.Clamp(r.Value, -1f, 1f) : r.Value;
                        o.Point = r.Point;
                        o.Owner = r.ModuleId;
                        o.Priority = r.Priority;
                        o.Reason = r.Reason;
                    }
                    else
                    {
                        RequestDropped?.Invoke(r, "lower priority");
                    }
                }
            }
            else
            {
                foreach (var r in _pending) RequestDropped?.Invoke(r, "inhibited");
            }

            // A physical correction takes the entire movement group away from live navigation.
            bool correction = false;
            for (int i = 0; i <= (int)InputChannel.Jump; i++)
                if (_output[i].Active && _output[i].Priority < InputPriority.Navigation) correction = true;
            if (correction)
                for (int i = 0; i <= (int)InputChannel.Jump; i++)
                    if (_output[i].Owner == NavigationClient.Owner) _output[i] = default;

            _pending.Clear();
            for (int i = 0; i < InputChannels.Count; i++)
                _lastOwner[i] = _output[i].Active ? _output[i].Owner : null;
            return _output;
        }

        /// <summary>Forget ownership and lockouts (e.g. after a scene change).</summary>
        public void Reset()
        {
            _pending.Clear();
            Array.Clear(_lockedUntil, 0, _lockedUntil.Length);
            Array.Clear(_lastOwner, 0, _lastOwner.Length);
            Array.Clear(_output, 0, _output.Length);
        }

        private static InputRequest ToRequest(InputChannel c, ChannelOutput o) =>
            new InputRequest(o.Owner, o.Priority, c, o.Value, o.Point, o.Reason);
    }
}
