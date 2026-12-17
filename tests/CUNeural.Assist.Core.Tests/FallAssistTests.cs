using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Math;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Assist.Core.State;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class FallAssistTests
    {
        readonly ModuleManager manager = new ModuleManager(new AssistConfig());
        readonly GameSnapshot s = Snap.Ok();
        readonly PlayerActivity player = new PlayerActivity();

        public FallAssistTests()
        {
            manager.Register(new FallAssist());
            s.Grounded = false;
            s.JumpCooldown = 0;
            s.Velocity = new Vec2(0, -14);
            var rope = new ClimbableInfo { BoundsMin = new Vec2(.5f, -2), BoundsMax = new Vec2(.5f, 2) };
            rope.Path.Add(rope.BoundsMin);
            rope.Path.Add(rope.BoundsMax);
            s.Climbables.Add(rope);
        }

        bool Grab()
        {
            var frame = manager.Tick(s, player);
            Assert.False(manager.IsFaulted("fall_assist"));
            foreach (var channel in InputChannels.All)
                if (channel != InputChannel.MoveY) Assert.False(frame.Outputs[(int)channel].Active);
            var up = frame.Outputs[(int)InputChannel.MoveY];
            if (up.Active) Assert.Equal(1f, up.Value);
            return up.Active;
        }

        [Fact]
        public void ReleasesOnGrab()
        {
            Assert.True(Grab());
            s.Climbing = true;
            Assert.False(Grab());
        }

        [Fact]
        public void RespectsStop()
        {
            Assert.True(Grab());
            manager.EmergencyStop.Engage(0, "test");
            Assert.False(Grab());
        }

        [Theory]
        [InlineData(InputChannel.Jump)]
        [InlineData(InputChannel.MoveY)]
        public void YieldsToPlayer(InputChannel channel)
        {
            player[channel] = true;
            Assert.False(Grab());
        }

        [Fact]
        public void RejectsUnsafeOrUnknownState()
        {
            s.JumpCooldown = float.NaN;
            Assert.False(Grab());
            s.JumpCooldown = .1f;
            Assert.False(Grab());
            s.JumpCooldown = 0;
            s.Grounded = true;
            Assert.False(Grab());
            s.Grounded = false;
            s.Standing = false;
            Assert.False(Grab());
            s.Standing = true;
            s.Minigame.Active = true;
            Assert.False(Grab());
            s.Minigame.Active = false;
            s.Climbables[0].SecondsSinceLastGrab = 1.25f;
            Assert.False(Grab());
            s.Climbables[0].SecondsSinceLastGrab = float.NaN;
            Assert.False(Grab());
            s.Climbables.Clear();
            Assert.False(Grab());
        }

        [Theory]
        [InlineData(14)]
        [InlineData(-10)]
        [InlineData(float.NaN)]
        public void SkipsSafeOrInvalidVelocity(float y)
        {
            s.Velocity = new Vec2(0, y);
            Assert.False(Grab());
        }
    }
}
