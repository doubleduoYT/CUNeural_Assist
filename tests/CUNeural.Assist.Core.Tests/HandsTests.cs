using System.Collections.Generic;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Physics;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class HandsTests
    {
        [Theory]
        [InlineData(100, 0)]
        [InlineData(65, 3)]
        public void DampedApproach(float consciousness, float strength)
        {
            var model = new MinigameHandModel { Consciousness = consciousness, StrengthFrom10 = strength };
            var feedback = new TremorCompensation();
            var target = new Vec2(180, 0);
            for (int i = 0; i < 180; ++i)
            {
                model.Step(feedback.Aim(target, model.Position, model.Velocity, consciousness, strength));
                Assert.InRange(model.Position.X, 0, 190);
            }
            Assert.InRange(model.Position.X, 179, 181);
            Assert.True(model.Velocity.Magnitude < 0.1f);
        }

        [Theory]
        [InlineData("SelfHarmMinigame", false)]
        [InlineData("AmputationMinigame", false)]
        [InlineData("SyringeMinigame", false)]
        [InlineData("KeypadMinigame", true)]
        public void RestrictAndCancel(string game, bool allowed)
        {
            var manager = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            var hands = new AutoHands();
            manager.Register(hands);
            var s = Snap.Ok();
            s.ScreenWidth = s.ScreenHeight = 1100;
            s.Consciousness = 100;
            s.StrengthSkill = 0;
            s.Minigame.Active = true;
            s.Minigame.TypeName = game;
            s.Minigame.WindowCenterScreen = new Vec2(550,550);
            var player = new PlayerActivity();
            var layout = new Dictionary<char,Vec2> { ['2'] = Vec2.Zero };
            Assert.Throws<System.ArgumentException>(() => hands.EnterPlayerCode("",layout,0));
            hands.EnterPlayerCode("22",layout,0);
            bool Press() => manager.Tick(s,player).Outputs[(int)InputChannel.Use].Pressed;
            Assert.Equal(allowed, Press());
            Assert.False(Press());
            s.Minigame.HandClicking = true;
            Assert.False(Press());
            s.Minigame.HandClicking = false;
            Assert.Equal(allowed, Press());
            player[InputChannel.Aim] = true;
            Assert.False(Press());
            Assert.False(hands.Running);
        }
    }
}
