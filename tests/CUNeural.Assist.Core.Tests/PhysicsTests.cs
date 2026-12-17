using System;
using System.Collections.Generic;
using CUNeural.Assist.Core.Controllers;
using CUNeural.Assist.Core.Math;
using CUNeural.Assist.Core.Physics;
using CUNeural.Assist.Core.State;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class TrajectoryTests
    {
        [Fact]
        public void Integrator_MatchesClosedForm_WithinOneStep()
        {
            var samples = new List<TrajectorySample>();
            float g = 9.81f, vy = 2f, drop = 10f, dt = 0.02f;
            TrajectoryPredictor.Predict(new Vec2(0, 0), new Vec2(0, vy), new Vec2(0, -g), 0f, dt, 3f, samples);
            int idx = samples.FindIndex(s => s.Position.Y <= -drop);
            float t = TrajectoryPredictor.TimeToDrop(drop, vy, g);
            Assert.InRange(samples[idx].Time, t - dt, t + 2 * dt);
            Assert.InRange(-samples[idx].Velocity.Y, TrajectoryPredictor.ImpactSpeed(drop, vy, g) - 0.5f,
                           TrajectoryPredictor.ImpactSpeed(drop, vy, g) + 0.5f);
        }

        [Fact]
        public void Drag_ReducesSpeed_AndInvalidInputsAreHandled()
        {
            var a = new List<TrajectorySample>();
            var b = new List<TrajectorySample>();
            TrajectoryPredictor.Predict(Vec2.Zero, Vec2.Zero, new Vec2(0, -9.81f), 0f, 0.02f, 2f, a);
            TrajectoryPredictor.Predict(Vec2.Zero, Vec2.Zero, new Vec2(0, -9.81f), 1f, 0.02f, 2f, b);
            Assert.True(System.Math.Abs(b[^1].Velocity.Y) < System.Math.Abs(a[^1].Velocity.Y));
            Assert.True(float.IsNaN(TrajectoryPredictor.TimeToDrop(1f, 0f, 0f)));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                TrajectoryPredictor.Predict(Vec2.Zero, Vec2.Zero, Vec2.Zero, 0f, 0f, 1f, a));
        }
    }

    public class FallRiskTests
    {
        [Theory]
        [InlineData(9.9f, FallTier.None)]
        [InlineData(12f, FallTier.Bruise)]
        [InlineData(35f, FallTier.Wound)]
        [InlineData(43f, FallTier.Dislocation)]
        [InlineData(70f, FallTier.Fracture)]
        public void Tiers_FollowGameThresholds(float force, FallTier expected)
        {
            var r = FallRiskModel.Assess(force, jumpSpeed: 10f);
            Assert.Equal(expected, r.Tier);
        }

        [Fact]
        public void Probabilities_AreMonotonic_AndBounded()
        {
            float prev = -1f;
            for (float f = 0f; f <= 100f; f += 2.5f)
            {
                var r = FallRiskModel.Assess(f, 10f);
                Assert.InRange(r.Severity, 0f, 1f);
                Assert.True(r.Severity >= prev);
                prev = r.Severity;
            }
            Assert.Equal(1f, FallRiskModel.Assess(80f, 10f).PFracture);
            Assert.Equal(0f, FallRiskModel.Assess(39f, 10f).PFracture);
        }

        [Fact]
        public void WeakMuscles_LowerThresholds()
        {
            var healthy = FallRiskModel.Assess(30f, 10f, 100f);
            var weak = FallRiskModel.Assess(30f, 10f, 20f);
            Assert.True(weak.PSkin > healthy.PSkin);
            Assert.True(weak.PDislocation >= healthy.PDislocation);
        }

        [Fact]
        public void UnknownJumpSpeed_IsUnknownRisk()
        {
            Assert.False(FallRiskModel.Assess(30f, float.NaN).Known);
        }

        [Fact]
        public void NormalImpact_UsesNormalComponentOnly()
        {
            Assert.Equal(5f, FallRiskModel.NormalImpact(new Vec2(12f, -5f), new Vec2(0, 1)), 4);
            Assert.Equal(12f, FallRiskModel.NormalImpact(new Vec2(12f, -5f), new Vec2(-3, 0)), 4);
        }
    }

    public class ClimbReachTests
    {
        private static ClimbableInfo Rope(int id, float x, float y0, float y1)
        {
            var c = new ClimbableInfo { Id = id, BoundsMin = new Vec2(x - 0.1f, y0), BoundsMax = new Vec2(x + 0.1f, y1) };
            c.Path.Add(new Vec2(x, y1));
            c.Path.Add(new Vec2(x, y0));
            return c;
        }

        [Fact]
        public void Grab_RequiresPathDistanceBelowOne()
        {
            var ropes = new List<ClimbableInfo> { Rope(1, 0f, 0f, 10f) };
            Assert.True(ClimbReach.CanGrabAt(new Vec2(0.9f, 5f), ropes, 0f, out _, out float d));
            Assert.Equal(0.9f, d, 4);
            Assert.False(ClimbReach.CanGrabAt(new Vec2(1.05f, 5f), ropes, 0f, out _, out _));
            Assert.False(ClimbReach.CanGrabAt(new Vec2(0f, 10.95f + 0.1f), ropes, 0f, out _, out _));
        }

        [Fact]
        public void PathWithFewerThanTwoPoints_IsNeverGrabbable_LikeTheGame()
        {
            var c = new ClimbableInfo { Id = 1, BoundsMin = Vec2.Zero, BoundsMax = Vec2.Zero };
            c.Path.Add(Vec2.Zero);
            Assert.False(ClimbReach.CanGrabAt(new Vec2(0.1f, 0f), new List<ClimbableInfo> { c }, 0f, out _, out _));
        }

        [Fact]
        public void OnlyTheClosestAabbIsConsidered_LikeTheGame()
        {
            // A short rope whose AABB is closer, but whose path is out of reach,
            // shadows a farther rope that would be in reach by path distance.
            var near = new ClimbableInfo { Id = 1, BoundsMin = new Vec2(0.3f, 0f), BoundsMax = new Vec2(3f, 0.2f) };
            near.Path.Add(new Vec2(3f, 0f));
            near.Path.Add(new Vec2(3f, 0.2f));
            var far = Rope(2, -0.8f, -5f, 5f);
            var ropes = new List<ClimbableInfo> { near, far };
            Assert.Same(near, ClimbReach.GameCandidate(Vec2.Zero, ropes));
            Assert.False(ClimbReach.CanGrabAt(Vec2.Zero, ropes, 0f, out _, out _));
        }

        [Fact]
        public void RegrabCooldown_IsRespected_AndAgesWithPredictionTime()
        {
            var r = Rope(1, 0f, 0f, 10f);
            r.SecondsSinceLastGrab = 1.0f;
            var ropes = new List<ClimbableInfo> { r };
            Assert.False(ClimbReach.CanGrabAt(new Vec2(0.5f, 5f), ropes, 0f, out _, out _));
            Assert.True(ClimbReach.CanGrabAt(new Vec2(0.5f, 5f), ropes, 0.3f, out _, out _));
        }

        [Fact]
        public void FirstGrab_FindsEarliestSampleOnFallingTrajectory()
        {
            var ropes = new List<ClimbableInfo> { Rope(7, 0.5f, 0f, 5f) };
            var traj = new List<TrajectorySample>();
            TrajectoryPredictor.Predict(new Vec2(0f, 12f), Vec2.Zero, new Vec2(0, -9.81f), 0f, 0.02f, 2f, traj);
            var w = ClimbReach.FirstGrab(traj, ropes, margin: 0.15f);
            Assert.True(w.Found);
            Assert.Equal(7, w.ClimbableId);
            Assert.True(traj[w.SampleIndex].Position.Y <= 5f + 0.85f);
            Assert.True(w.SampleIndex == 0 || traj[w.SampleIndex - 1].Position.Y > 5f + 0.35f);
        }
    }

    public class MinigameHandModelTests
    {
        [Fact]
        public void FirstStep_MatchesHandComputedValues()
        {
            var m = new MinigameHandModel { Consciousness = 100f, StrengthFrom10 = 0f };
            m.Step(new Vec2(100f, 0f));
            // desired = clampMag(100*0.25, 75) = 25; v = lerp(0, 25, 4/60) = 1.6667; v *= (1 - 1.5/60)
            float v = 25f * (4f / 60f) * (1f - 1.5f / 60f);
            Assert.Equal(v, m.Velocity.X, 4);
            Assert.Equal(v * 2f, m.Position.X, 4); // pos += v * (1/60) * 120
        }

        [Fact]
        public void ConvergesToTarget_AndStaysInWindow()
        {
            var m = new MinigameHandModel { Consciousness = 100f, StrengthFrom10 = 5f };
            var target = new Vec2(300f, -200f);
            for (int i = 0; i < 600; i++) m.Step(target);
            Assert.True(Vec2.Distance(m.Position, target) < 2f);

            for (int i = 0; i < 600; i++) m.Step(new Vec2(5000f, 5000f));
            Assert.Equal(MinigameHandModel.WindowHalfSize, m.Position.X);
            Assert.Equal(MinigameHandModel.WindowHalfSize, m.Position.Y);
        }

        [Fact]
        public void LowConsciousness_SlowsTheHand()
        {
            static int RiseSteps(float consciousness)
            {
                var m = new MinigameHandModel { Consciousness = consciousness };
                for (int i = 1; i < 1000; i++)
                {
                    m.Step(new Vec2(400, 0));
                    if (m.Position.X >= 360f) return i; // 90 % of target
                }
                return int.MaxValue;
            }
            Assert.True(RiseSteps(40f) > RiseSteps(100f));
        }

        [Fact]
        public void FullConsciousness_IsUnderdamped_AndOvershoots()
        {
            // Finding: pointing straight at the target overshoots it. AutoHands must not rely on
            // "pointer = target" when it needs to stop precisely (Phase 3 controller requirement).
            var m = new MinigameHandModel { Consciousness = 100f };
            float peak = 0f;
            for (int i = 0; i < 120; i++) { m.Step(new Vec2(300, 0)); peak = System.Math.Max(peak, m.Position.X); }
            Assert.True(peak > 330f, "expected >10 % overshoot, peak " + peak);
        }

        [Fact]
        public void ScreenWindowMapping_RoundTrips()
        {
            var c = new Vec2(960, 540);
            var w = MinigameHandModel.ScreenToWindow(new Vec2(1200, 300), c, 0.75f);
            var s = MinigameHandModel.WindowToScreen(w, c, 0.75f);
            Assert.Equal(1200f, s.X, 3);
            Assert.Equal(300f, s.Y, 3);
        }

        [Fact]
        public void NonFiniteState_IsReset()
        {
            var m = new MinigameHandModel { Position = new Vec2(float.NaN, 0) };
            m.Step(Vec2.Zero);
            Assert.True(m.Position.IsFinite);
        }
    }

    public class PidTests
    {
        [Fact]
        public void TracksSetpoint_OnFirstOrderPlant()
        {
            var pid = new Pid(2f, 1f, 0.05f) { OutputMin = -5f, OutputMax = 5f };
            float x = 0f, dt = 1f / 60f;
            for (int i = 0; i < 600; i++)
            {
                float u = pid.Update(1f, x, dt);
                x += (u - 0.5f * x) * dt; // x' = u - 0.5x
            }
            Assert.InRange(x, 0.98f, 1.02f);
        }

        [Fact]
        public void AntiWindup_LimitsIntegralWhileSaturated()
        {
            var pid = new Pid(1f, 10f, 0f) { OutputMin = -1f, OutputMax = 1f };
            for (int i = 0; i < 600; i++) pid.Update(100f, 0f, 1f / 60f);
            Assert.True(pid.Integral < 2f);
        }

        [Fact]
        public void InvalidInputs_ProduceZero()
        {
            var pid = new Pid(1f, 0f, 0f);
            Assert.Equal(0f, pid.Update(float.NaN, 0f, 0.01f));
            Assert.Equal(0f, pid.Update(1f, 0f, 0f));
        }
    }
}
