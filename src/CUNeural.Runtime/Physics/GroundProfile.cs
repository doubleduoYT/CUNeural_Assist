using System.Collections.Generic;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;

namespace CUNeural.Runtime.Physics
{
    /// <summary>Where a predicted trajectory meets the probed ground.</summary>
    public struct ImpactPrediction
    {
        /// <summary>True if the trajectory reaches probed ground within the horizon.</summary>
        public bool Found;
        public float Time;
        public Vec2 Position;
        public Vec2 Velocity;
        public Vec2 Normal;
        /// <summary>Impact force as the game computes it: |v · n| (static ground).</summary>
        public float NormalSpeed;
        /// <summary>True when no ground was found and <see cref="NormalSpeed"/> is a lower bound (|vy| at horizon end).</summary>
        public bool LowerBoundOnly;
    }

    /// <summary>
    /// Piecewise ground height from the snapshot's downward probes, relative to the body position at
    /// observation time. Columns outside the probe span are unknown (never guessed).
    /// </summary>
    public static class GroundProfile
    {
        /// <summary>Ground y under world x, or NaN if unknown.</summary>
        public static float HeightAt(float worldX, Vec2 observedFrom, IReadOnlyList<GroundProbe> probes, out Vec2 normal)
        {
            normal = new Vec2(0f, 1f);
            if (probes == null || probes.Count == 0) return float.NaN;
            float dx = worldX - observedFrom.X;
            int best = -1;
            float bestD = float.PositiveInfinity;
            for (int i = 0; i < probes.Count; i++)
            {
                float d = System.Math.Abs(probes[i].OffsetX - dx);
                if (d < bestD) { bestD = d; best = i; }
            }
            float spacing = probes.Count > 1 ? System.Math.Abs(probes[probes.Count - 1].OffsetX - probes[0].OffsetX) / (probes.Count - 1) : 1f;
            if (best < 0 || !MathUtil.IsFinite(spacing) || bestD > spacing * 0.5f + 1e-4f) return float.NaN;
            var p = probes[best];
            if (p.Normal.IsFinite && p.Normal.Magnitude > 0.1f) normal = p.Normal.Normalized;
            return p.HitY;
        }

        public static ImpactPrediction FindImpact(IReadOnlyList<TrajectorySample> trajectory, Vec2 observedFrom,
                                                  float feetOffsetY, IReadOnlyList<GroundProbe> probes)
        {
            var r = new ImpactPrediction { Time = float.NaN };
            if (trajectory == null || trajectory.Count == 0) return r;
            float feet = MathUtil.IsFinite(feetOffsetY) ? feetOffsetY : 0f;
            for (int i = 1; i < trajectory.Count; i++)
            {
                var s = trajectory[i];
                float gy = HeightAt(s.Position.X, observedFrom, probes, out var n);
                if (!MathUtil.IsFinite(gy)) continue;
                if (s.Position.Y - feet <= gy && s.Velocity.Y < 0f)
                {
                    r.Found = true;
                    r.Time = s.Time;
                    r.Position = s.Position;
                    r.Velocity = s.Velocity;
                    r.Normal = n;
                    r.NormalSpeed = FallRiskModel.NormalImpact(s.Velocity, n);
                    return r;
                }
            }
            var last = trajectory[trajectory.Count - 1];
            r.LowerBoundOnly = true;
            r.Velocity = last.Velocity;
            r.NormalSpeed = System.Math.Abs(System.Math.Min(0f, last.Velocity.Y));
            r.Time = last.Time;
            return r;
        }
    }

    /// <summary>
    /// Estimates the game's private jump cooldown from observable events, in game time:
    /// a grab sets 0.5 s, a jump (or wall jump) 0.25 s (Body.StartClimbing / Body.Jump).
    /// When a backend can read the value directly, it is used instead.
    /// </summary>
    public sealed class JumpCooldownEstimator
    {
        public const float AfterGrab = 0.5f;
        public const float AfterJump = 0.25f;

        private double _until = double.NegativeInfinity;
        private bool _hasPrev;
        private bool _prevClimbing;
        private double _lastTime;
        private float _prevVy;

        public void Observe(GameSnapshot s)
        {
            if (s == null || !s.Valid || double.IsNaN(s.GameTime) || double.IsInfinity(s.GameTime))
            { Reset(); return; }
            if (s.GameTime < _lastTime) Reset();
            _lastTime = s.GameTime;
            if (_hasPrev)
            {
                if (s.Climbing && !_prevClimbing) _until = s.GameTime + AfterGrab;
                float jumpKick = MathUtil.IsFinite(s.JumpSpeed) ? 0.5f * s.JumpSpeed : 3f;
                if (s.Velocity.Y - _prevVy > jumpKick && s.Velocity.Y > 0f)
                    _until = System.Math.Max(_until, s.GameTime + AfterJump);
                if (_prevClimbing && !s.Climbing && s.Velocity.Y > 0f)
                    _until = System.Math.Max(_until, s.GameTime + AfterJump);
            }
            _prevClimbing = s.Climbing;
            _prevVy = s.Velocity.Y;
            _hasPrev = true;
        }

        /// <summary>Remaining cooldown at game time <paramref name="gameTime"/> (≥ 0).</summary>
        public float Remaining(GameSnapshot s)
        {
            if (s != null && MathUtil.IsFinite(s.JumpCooldown)) return System.Math.Max(0f, s.JumpCooldown);
            double now = s?.GameTime ?? 0;
            return (float)System.Math.Max(0.0, _until - now);
        }

        public void Reset() { _hasPrev = false; _until = double.NegativeInfinity; }
    }
}
