using System.Collections.Generic;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Physics;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class FallTests
    {
        private readonly ModuleManager manager = new ModuleManager(new AssistConfig());
        private readonly GameSnapshot s = Snap.Ok();
        private readonly FallAssist fall = new FallAssist();
        private readonly PlayerActivity player = new PlayerActivity();

        public FallTests()
        {
            manager.Register(fall);
            s.Grounded = false;
            s.Position = new Vec2(0, 10);
            s.Velocity = new Vec2(0, -12);
            s.FeetOffsetY = 1;
            for (int i = -8; i <= 8; i++)
                s.GroundProbes.Add(new GroundProbe { OffsetX = i, HitY = 0, Normal = new Vec2(0,1) });
            Rope(0);
        }

        private void Rope(float x)
        {
            var c = new ClimbableInfo { BoundsMin = new Vec2(x,2), BoundsMax = new Vec2(x,12) };
            c.Path.Add(c.BoundsMin);
            c.Path.Add(c.BoundsMax);
            s.Climbables.Add(c);
        }

        private ChannelOutput Tick(InputChannel channel = InputChannel.MoveY) =>
            manager.Tick(s, player).Outputs[(int)channel];

        [Theory]
        [InlineData(InputChannel.Jump)]
        [InlineData(InputChannel.MoveY)]
        public void PlayerInputOnFirstFramePreventsCatch(InputChannel channel)
        {
            player[channel] = true;
            Assert.DoesNotContain(manager.Tick(s, player).Outputs, o => o.Active);
            Assert.False(manager.IsFaulted(fall.Id));
        }

        [Theory]
        [InlineData("stop")]
        [InlineData("focus")]
        [InlineData("online")]
        [InlineData("minigame")]
        [InlineData("invalid")]
        public void InhibitDuringCatchReleasesEveryChannel(string reason)
        {
            Assert.True(Tick().Pressed);
            switch (reason)
            {
                case "stop": manager.EmergencyStop.Engage(0, "test"); break;
                case "focus": s.HasFocus = false; break;
                case "online": s.Online = true; break;
                case "minigame": s.Minigame.Active = true; break;
                case "invalid": s.Valid = false; break;
            }
            Assert.DoesNotContain(manager.Tick(s, player).Outputs, o => o.Active);
            Assert.False(manager.IsFaulted(fall.Id));
        }

        [Theory]
        [InlineData(0.5f, false, false)]
        [InlineData(1f, true, false)]
        [InlineData(1f, false, true)]
        public void CompatibilityRangeHonoursStaminaAndControls(float stamina, bool reversed, bool expect)
        {
            s.CompatibilityGrabInRange = true;
            s.Climbables.Clear();
            s.Stamina = stamina;
            s.ReversedControls = reversed;
            Assert.Equal(expect, Tick().Pressed);
        }

        [Fact]
        public void GrabAndRelease()
        {
            Assert.True(Tick().Pressed);
            Assert.InRange(fall.Impact.Time, 0.58f, 0.62f);
            Assert.True(fall.Risk.Known);
            s.Climbing = true;
            Assert.False(Tick().Active);
        }

        [Theory]
        [InlineData("ragdoll")]
        [InlineData("cooldown")]
        [InlineData("regrab")]
        [InlineData("missing")]
        [InlineData("harmless")]
        [InlineData("invalid")]
        [InlineData("unreachable")]
        [InlineData("unknown")]
        public void Skip(string reason)
        {
            switch (reason)
            {
                case "ragdoll": s.Standing = false; break;
                case "cooldown": s.JumpCooldown = 1; break;
                case "regrab": s.Climbables[0].SecondsSinceLastGrab = 0; break;
                case "missing": s.GroundProbes.Clear(); break;
                case "harmless": s.JumpSpeed = 30; break;
                case "invalid": s.FeetOffsetY = float.NaN; break;
                case "unreachable": s.Climbables.Clear(); Rope(10); break;
                case "unknown": s.Climbables[0].SecondsSinceLastGrab = float.NaN; break;
            }
            Assert.DoesNotContain(manager.Tick(s, player).Outputs, o => o.Active);
        }

        [Fact]
        public void StopAfterFailedCatch()
        {
            Assert.True(Tick().Active);
            s.UnscaledTime = 0.7;
            Assert.False(Tick().Active);
        }

        [Fact]
        public void CrossChannelOverrideEvenWithZeroLockout()
        {
            manager.Config.PlayerOverrideLockoutSeconds = 0;
            Assert.True(Tick().Active);
            player[InputChannel.MoveX] = true;
            Assert.False(Tick().Active);
            player.Clear();
            Assert.False(Tick().Active);
        }

        [Theory]
        [InlineData(0,100,100)]
        [InlineData(100,5,100)]
        [InlineData(100,100,5)]
        public void LimitedCapacityAvoidsSpeculativeSteering(float stamina,float muscle,float consciousness)
        {
            s.Stamina = stamina;
            s.MinMuscleHealth = muscle;
            s.Consciousness = consciousness;
            s.Mass = 1;
            s.MoveForce = 10;
            s.ActualMaxSpeed = 3;
            s.Climbables.Clear();
            Rope(-1.3f);
            Assert.False(Tick(InputChannel.MoveX).Active);
        }

        [Fact]
        public void SteerOnlyWhenNecessary()
        {
            s.Mass = 1;
            s.MoveForce = 10;
            s.ActualMaxSpeed = 3;
            Assert.False(Tick(InputChannel.MoveX).Active);
            s.Climbables.Clear();
            Rope(-1.3f);
            Assert.Equal(-1, Tick(InputChannel.MoveX).Value);
        }

        [Fact]
        public void ItemSwitchClearsStaleFacts()
        {
            s.HeldItemIds[0] = "pickaxe";
            s.RefreshActiveItem();
            Assert.Equal("pickaxe", s.ActiveItem.Id);
            s.ActiveItem.Condition = 90;
            s.HandSlot = 1;
            s.RefreshActiveItem();
            Assert.False(s.ActiveItem.Present);
            Assert.True(float.IsNaN(s.ActiveItem.Condition));
        }

        [Fact]
        public void CooldownUsesGameClockAndResetsOnTimeReversal()
        {
            var c = new JumpCooldownEstimator();
            c.Observe(s);
            s.GameTime = 2;
            s.Climbing = true;
            c.Observe(s);
            s.GameTime += 0.125;
            Assert.Equal(0.375f, c.Remaining(s));
            s.GameTime = 0;
            c.Observe(s);
            Assert.Equal(0, c.Remaining(s));
            s.Velocity = new Vec2(0, 10);
            c.Observe(s);
            Assert.Equal(0.25f, c.Remaining(s));
        }

        [Fact]
        public void ForceDividedByMassAndCapped()
        {
            var path = new List<TrajectorySample>();
            TrajectoryPredictor.PredictSteered(Vec2.Zero, Vec2.Zero, Vec2.Zero, 0, 2, 8, 1, 1, 0.25f, 1, path);
            Assert.Equal(1, path[4].Velocity.X);
            Assert.Equal(1, path[4].Position.X);
            var hit = GroundProfile.FindImpact(path, Vec2.Zero, 1, null);
            Assert.True(hit.LowerBoundOnly);
            Assert.False(hit.Found);
        }
    }
}
