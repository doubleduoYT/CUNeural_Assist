using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class MiningTests
    {
        [Theory]
        [InlineData("pickaxe", -3, false, true)]
        [InlineData("woodpickaxe", -3, true, false)]
        [InlineData("pickaxe", 3, false, false)]
        [InlineData("hammer", -3, false, false)]
        public void BrakeOnlyObservedKick(string tool, float speed, bool manual, bool expected)
        {
            var m = new ModuleManager(new AssistConfig { Level = AssistLevel.Smart });
            m.Register(new MiningAssist());
            var s = Snap.Ok();
            s.Mass = 100;
            s.MoveForce = 200;
            s.HeldItemIds[0] = tool;
            s.RefreshActiveItem();
            s.AimWorld = new Vec2(1,0);
            s.AttackCooldown = 0;
            var p = new PlayerActivity { [InputChannel.Use] = true };
            m.Tick(s,p);
            p[InputChannel.MoveX] = manual;
            s.AttackCooldown = 1;
            s.Velocity = new Vec2(speed,0);
            Assert.Equal(expected, m.Tick(s,p).Outputs[0].Pressed);
            s.Velocity = new Vec2(-0.05f,0);
            Assert.False(m.Tick(s,p).Outputs[0].Active);
            s.Velocity = new Vec2(-1,0);
            Assert.False(m.Tick(s,p).Outputs[0].Active);
        }

        [Fact]
        public void ImpulseUsesObservedMultiplier()
        {
            Assert.Equal(-5.6f, MiningAssist.RecoilX("woodpickaxe", new Vec2(1,0), 100, 2));
        }
    }
}
