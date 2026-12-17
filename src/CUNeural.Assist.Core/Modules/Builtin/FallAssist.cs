using System.Collections.Generic;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Physics;

namespace CUNeural.Assist.Core.Modules.Builtin
{
    public sealed class FallAssist : AssistModule
    {
        public override string Id => "fall_assist";
        public override InputPriority Priority => InputPriority.Survival;
        private readonly List<TrajectorySample> path = new List<TrajectorySample>(256);
        private readonly JumpCooldownEstimator cooldown = new JumpCooldownEstimator();
        private double started = double.NaN;
        private bool cancelled;
        public ImpactPrediction Impact { get; private set; }
        public FallRisk Risk { get; private set; }
        public override string Status => cancelled ? "cancelled" :
            Impact.Found ? $"{Risk.Tier} in {Impact.Time:F2}s" : "watching";

        public override void OnSuspended()
        {
            started = double.NaN;
            cancelled = false;
            cooldown.Reset();
            Impact = default;
            Risk = new FallRisk { Ratio = float.NaN };
        }

        public override void Tick(GameSnapshot s, ModuleContext ctx)
        {
            cooldown.Observe(s);
            Impact = default;
            Risk = new FallRisk { Ratio = float.NaN };
            if (s.Grounded || s.Climbing || s.Velocity.Y >= 0)
            {
                started = double.NaN;
                cancelled = false;
                return;
            }
            foreach (var channel in InputChannels.All)
                if (ctx.IsPlayerLocked(channel)) cancelled = true;
            if (ctx.Now - started >= 0.65) cancelled = true;
            if (cancelled || s.ReversedControls || !s.Conscious || !s.Standing || s.GameplayUiOpen || s.Minigame.Active ||
                !(ctx.Strength > 0) || !s.Position.IsFinite || !s.Velocity.IsFinite || !s.Gravity.IsFinite ||
                !(s.FixedDeltaTime >= 0.001f && s.FixedDeltaTime <= 0.1f) ||
                !(s.LinearDrag >= 0) || !(s.FeetOffsetY > 0) || !MathUtil.IsFinite(s.FeetOffsetY) ||
                !(s.TimeScale > 0) || double.IsNaN(s.GameTime) || double.IsInfinity(s.GameTime)) return;

            Impact = Predict(s, 0);
            if (!Impact.Found) return;
            Risk = FallRiskModel.Assess(Impact.NormalSpeed, s.JumpSpeed,
                MathUtil.IsFinite(s.MinMuscleHealth) ? s.MinMuscleHealth : 0);
            if (!Risk.Known || Risk.Tier == FallTier.None) return;

            float ready = cooldown.Remaining(s);
            if (s.CompatibilityGrabInRange && s.Stamina > 0.5f && ready <= 0)
            {
                if (double.IsNaN(started)) started = ctx.Now;
                ctx.Axis(InputChannel.MoveY, 1, "port climb in range");
                return;
            }
            if (s.Climbables.Count == 0) return;
            float best = Window(s, Impact, ready);
            int steer = 0;
            // Prefer a passive catch. Only steer for a short, observed pre-impact window.
            float Capacity(float value) => MathUtil.IsFinite(value) ? MathUtil.Clamp01(value / 50) :
                (s.Source == DataSource.Actual ? 0 : 1);
            float fitness = System.Math.Min(Capacity(s.Consciousness),
                System.Math.Min(Capacity(s.MinMuscleHealth),Capacity(s.Stamina)));
            float reachTime = 0.4f * ctx.Strength * fitness;
            if (float.IsInfinity(best) && reachTime > 0 && s.Mass > 0 && s.MoveForce > 0 && s.ActualMaxSpeed > 0 &&
                MathUtil.IsFinite(s.Mass) && MathUtil.IsFinite(s.MoveForce) && MathUtil.IsFinite(s.ActualMaxSpeed))
            {
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    var hit = Predict(s, dir);
                    if (!hit.Found || hit.Normal.Y < 0.65f || hit.NormalSpeed > Impact.NormalSpeed + 0.1f) continue;
                    float time = Window(s, hit, ready);
                    if (time <= reachTime && time + 2 * s.FixedDeltaTime < hit.Time && time < best) { best = time; steer = dir; }
                }
            }
            if (best > 0.4f || (steer == 0 && best > 2 * s.FixedDeltaTime)) return;
            if (double.IsNaN(started)) started = ctx.Now;
            if (steer != 0) ctx.Axis(InputChannel.MoveX, steer, "short air correction");
            if (ready <= 0 && best <= 2 * s.FixedDeltaTime)
                ctx.Axis(InputChannel.MoveY, 1, "fall catch");
        }

        private ImpactPrediction Predict(GameSnapshot s, int steer)
        {
            TrajectoryPredictor.PredictSteered(s.Position, s.Velocity, s.Gravity, s.LinearDrag,
                s.Mass, s.MoveForce, s.ActualMaxSpeed, steer, s.FixedDeltaTime, 3, path);
            return GroundProfile.FindImpact(path, s.Position, s.FeetOffsetY, s.GroundProbes);
        }

        private float Window(GameSnapshot s, ImpactPrediction hit, float ready)
        {
            foreach (var sample in path)
            {
                if (sample.Time >= hit.Time || sample.Time > 0.65f) break;
                if (sample.Time < ready) continue;
                if (ClimbReach.CanGrabAt(sample.Position, s.Climbables, sample.Time, out _, out float d)
                    && d < 0.95f) return sample.Time;
            }
            return float.PositiveInfinity;
        }
    }
}
