using System.Collections.Generic;
using CUNeural.Runtime.Input;

namespace CUNeural.Assist.Core.Modules
{
    /// <summary>
    /// Enforces "no destination movement" inside CUNeural_Assist (that belongs to CUNeural_Navigator):
    /// an Assist module may hold a locomotion channel (MoveX, MoveY, Jump) active for at most
    /// <see cref="MaxHoldSeconds"/> continuously, after which its requests on that channel are refused
    /// until it has stopped requesting it for <see cref="CooldownSeconds"/>. Short corrective pulses
    /// (recoil counter-steer, a grab press, local balance) fit well inside the budget; walking
    /// somewhere does not. The limits are constants on purpose: config cannot widen them.
    /// </summary>
    public sealed class LocomotionGuard
    {
        public const float MaxHoldSeconds = 2.0f;
        public const float CooldownSeconds = 1.0f;
        /// <summary>A gap longer than this between active requests ends a hold.</summary>
        public const float GapSeconds = 0.15f;

        private sealed class Track
        {
            public double HoldStart = double.NaN;
            public double LastActive = double.NegativeInfinity;
            public bool Blocked;
        }

        private readonly Dictionary<string, Track> _tracks = new Dictionary<string, Track>();

        public long Refusals { get; private set; }

        public static bool IsLocomotion(InputChannel c) =>
            c == InputChannel.MoveX || c == InputChannel.MoveY || c == InputChannel.Jump;

        /// <summary>Returns false if the request must be refused.</summary>
        public bool Allow(string moduleId, InputChannel c, float value, double now)
        {
            if (!IsLocomotion(c)) return true;
            bool active = c == InputChannel.Jump ? value > 0.5f : System.Math.Abs(value) > 0.05f;
            string key = moduleId + "/" + (int)c;
            if (!_tracks.TryGetValue(key, out var t)) _tracks[key] = t = new Track();

            if (t.Blocked)
            {
                if (now - t.LastActive >= CooldownSeconds) { t.Blocked = false; t.HoldStart = double.NaN; }
                else
                {
                    // Requests (even neutral ones) during the cooldown keep it blocked only if active.
                    if (active) { t.LastActive = now; Refusals++; return false; }
                    return true;
                }
            }

            if (!active) return true;
            if (double.IsNaN(t.HoldStart) || now - t.LastActive > GapSeconds) t.HoldStart = now;
            t.LastActive = now;
            if (now - t.HoldStart > MaxHoldSeconds)
            {
                t.Blocked = true;
                Refusals++;
                return false;
            }
            return true;
        }

        public void Reset(string moduleId)
        {
            foreach (var c in new[] { InputChannel.MoveX, InputChannel.MoveY, InputChannel.Jump })
            {
                // keep an active block (suspending must not be a way around the cooldown)
                if (_tracks.TryGetValue(moduleId + "/" + (int)c, out var t) && !t.Blocked) t.HoldStart = double.NaN;
            }
        }
    }
}
