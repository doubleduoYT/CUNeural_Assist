using System;
using System.Collections.Generic;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Math;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class InputArbiterTests
    {
        [Fact]
        public void LowestPriorityValueWins_RegardlessOfSubmissionOrder()
        {
            var a = new InputArbiter();
            a.Submit(Req.Axis("eff", InputPriority.Efficiency, InputChannel.MoveX, -1f));
            a.Submit(Req.Axis("fall", InputPriority.Survival, InputChannel.MoveX, 1f));
            a.Submit(Req.Axis("mine", InputPriority.Physical, InputChannel.MoveX, -0.5f));
            var o = a.Resolve(0, new PlayerActivity(), inhibited: false);
            Assert.True(o[(int)InputChannel.MoveX].Active);
            Assert.Equal("fall", o[(int)InputChannel.MoveX].Owner);
            Assert.Equal(1f, o[(int)InputChannel.MoveX].Value);
        }

        [Fact]
        public void EqualPriority_FirstSubmissionWins()
        {
            var a = new InputArbiter();
            a.Submit(Req.Axis("first", InputPriority.Physical, InputChannel.MoveY, 1f));
            a.Submit(Req.Axis("second", InputPriority.Physical, InputChannel.MoveY, -1f));
            var o = a.Resolve(0, new PlayerActivity(), false);
            Assert.Equal("first", o[(int)InputChannel.MoveY].Owner);
        }

        [Fact]
        public void ChannelsAreIndependent()
        {
            var a = new InputArbiter();
            a.Submit(Req.Axis("x", InputPriority.Physical, InputChannel.MoveX, 1f));
            a.Submit(Req.Point("aim", InputPriority.Interaction, new Vec2(10, 20)));
            var o = a.Resolve(0, new PlayerActivity(), false);
            Assert.Equal("x", o[(int)InputChannel.MoveX].Owner);
            Assert.Equal("aim", o[(int)InputChannel.Aim].Owner);
            Assert.Equal(new Vec2(10, 20), o[(int)InputChannel.Aim].Point);
            Assert.False(o[(int)InputChannel.Use].Active);
        }

        [Fact]
        public void PlayerInput_ReleasesChannelSameFrame_AndLocksItForLockout()
        {
            var a = new InputArbiter { PlayerLockoutSeconds = 0.5f };
            var player = new PlayerActivity();
            player[InputChannel.MoveX] = true;
            a.Submit(Req.Axis("fall", InputPriority.Survival, InputChannel.MoveX, 1f));
            a.Submit(Req.Axis("fall", InputPriority.Survival, InputChannel.MoveY, 1f));
            var o = a.Resolve(10.0, player, false);
            Assert.False(o[(int)InputChannel.MoveX].Active);
            Assert.True(o[(int)InputChannel.MoveY].Active); // other channel unaffected

            player.Clear();
            a.Submit(Req.Axis("fall", InputPriority.Survival, InputChannel.MoveX, 1f));
            Assert.False(a.Resolve(10.4, player, false)[(int)InputChannel.MoveX].Active);

            a.Submit(Req.Axis("fall", InputPriority.Survival, InputChannel.MoveX, 1f));
            Assert.True(a.Resolve(10.51, player, false)[(int)InputChannel.MoveX].Active);
        }

        [Fact]
        public void GlobalPlayerActivity_LocksEveryChannel()
        {
            var a = new InputArbiter();
            var player = new PlayerActivity { Global = true };
            foreach (var c in InputChannels.All)
                a.Submit(new InputRequest("m", InputPriority.Survival, c, 1f, new Vec2(1, 1), ""));
            var o = a.Resolve(0, player, false);
            foreach (var c in InputChannels.All) Assert.False(o[(int)c].Active);
        }

        [Fact]
        public void Inhibit_ReleasesEverything_AndClearsPending()
        {
            var a = new InputArbiter();
            var dropped = new List<string>();
            a.RequestDropped += (r, why) => dropped.Add(why);
            a.Submit(Req.Axis("fall", InputPriority.Survival, InputChannel.MoveX, 1f));
            var o = a.Resolve(0, new PlayerActivity(), inhibited: true);
            Assert.All(o, x => Assert.False(x.Active));
            Assert.Contains("inhibited", dropped);
            Assert.Empty(a.Pending);
            // next frame starts clean
            Assert.All(a.Resolve(0.1, new PlayerActivity(), false), x => Assert.False(x.Active));
        }

        [Fact]
        public void RequestsLastOneFrameOnly()
        {
            var a = new InputArbiter();
            a.Submit(Req.Axis("m", InputPriority.Physical, InputChannel.MoveX, 1f));
            Assert.True(a.Resolve(0, new PlayerActivity(), false)[(int)InputChannel.MoveX].Active);
            Assert.False(a.Resolve(0.016, new PlayerActivity(), false)[(int)InputChannel.MoveX].Active);
        }

        [Fact]
        public void PlayerOverrideOfOwnedChannel_IsReported()
        {
            var a = new InputArbiter();
            var overrides = new List<(InputChannel, string)>();
            a.PlayerOverrodeAssist += (c, owner) => overrides.Add((c, owner));
            a.Submit(Req.Axis("mine", InputPriority.Physical, InputChannel.MoveX, 1f));
            a.Resolve(0, new PlayerActivity(), false);
            var p = new PlayerActivity();
            p[InputChannel.MoveX] = true;
            a.Resolve(0.016, p, false);
            Assert.Single(overrides);
            Assert.Equal((InputChannel.MoveX, "mine"), overrides[0]);
        }

        [Fact]
        public void AxisValuesAreClamped_NonFiniteRejected()
        {
            var a = new InputArbiter();
            a.Submit(Req.Axis("m", InputPriority.Physical, InputChannel.MoveX, 7f));
            a.Submit(Req.Axis("m", InputPriority.Survival, InputChannel.MoveY, float.NaN));
            a.Submit(Req.Point("m", InputPriority.Survival, new Vec2(float.PositiveInfinity, 0)));
            var o = a.Resolve(0, new PlayerActivity(), false);
            Assert.Equal(1f, o[(int)InputChannel.MoveX].Value);
            Assert.False(o[(int)InputChannel.MoveY].Active);
            Assert.False(o[(int)InputChannel.Aim].Active);
        }

        [Fact]
        public void PlayerPriorityIsReserved()
        {
            Assert.Throws<ArgumentException>(() =>
                new InputRequest("m", InputPriority.Player, InputChannel.MoveX, 1f, Vec2.Zero, ""));
        }
    }
}
