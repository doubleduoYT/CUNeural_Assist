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
        [InlineData(true)]
        [InlineData(false)]
        public void PlayerSelectedLockAngleStopsOnResistance(bool equipped)
        {
            using var manager = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            var hands = new AutoHands();
            manager.Register(hands);
            var s = Snap.Ok();
            s.ScreenWidth = s.ScreenHeight = 1100;
            s.Consciousness = 100;
            s.StrengthSkill = 0;
            var m = s.Minigame;
            m.Active = true;
            m.TypeName = "LockpingMinigame";
            m.HasPick = equipped;
            m.LockProgress = 0;
            m.HandPos = new Vec2(0,221);
            m.WindowCenterScreen = new Vec2(550,550);
            hands.HoldPick(m.HandPos,0);
            bool Press() => manager.Tick(s,null).Outputs[(int)InputChannel.Use].Pressed;
            Assert.Equal(equipped,Press());
            m.HandClicking = true;
            s.GameTime = 0.04;
            m.LockProgress = 0.03f;
            Assert.Equal(equipped,Press());
            s.GameTime = 0.18;
            Assert.False(Press());
            Assert.False(hands.Running);
        }

        [Fact]
        public void LanguagesAndStrengthRoundTrip()
        {
            var cfg = new AssistConfig { Language = "ko" };
            cfg.Module("tremor").Strength = 0.62f;
            var loaded = AssistConfig.FromIni(cfg.ToIni());
            Assert.Equal("ko",loaded.Language);
            Assert.Equal(0.62f,loaded.Module("tremor").Strength);
        }

        [Theory]
        [InlineData(30, 0.4f, true)]
        [InlineData(20, 0.4f, false)]
        [InlineData(30, 1, false)]
        [InlineData(30, float.NaN, false)]
        [InlineData(30, 0.4f, true, true)]
        [InlineData(30, float.NaN, false, true)]
        public void CrankRequiresChargeAndStamina(float stamina, float charge, bool allowed, bool port = false)
        {
            var manager = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            var hands = new AutoHands();
            manager.Register(hands);
            var s = Snap.Ok();
            s.Stamina = stamina;
            s.ScreenWidth = s.ScreenHeight = 1100;
            s.Consciousness = 100;
            s.StrengthSkill = 0;
            var m = s.Minigame;
            m.Active = true;
            m.TypeName = port ? "HGHandCrankMinigame" : "HandCrankMinigame";
            m.WindowCenterScreen = new Vec2(550,550);
            m.HandPos = m.CrankHandle = new Vec2(port ? 160 : 412,0);
            m.CrankCharge = charge;
            hands.StartCrank(0,port);
            bool Held() => manager.Tick(s,null).Outputs[(int)InputChannel.Use].Pressed;
            Assert.Equal(allowed,Held());
            m.HandClicking = true;
            Assert.Equal(allowed,Held());
            s.UnscaledTime = 5;
            Assert.False(Held());
            Assert.False(hands.Running);
        }

        [Fact]
        public void MissedKeypadClickCancelsInsteadOfRetrying()
        {
            var manager = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            var hands = new AutoHands();
            manager.Register(hands);
            var s = Snap.Ok();
            s.ScreenWidth = s.ScreenHeight = 1100;
            s.Consciousness = 100;
            s.StrengthSkill = 0;
            var m = s.Minigame;
            m.Active = true;
            m.TypeName = "KeypadMinigame";
            m.KeypadLength = 0;
            m.WindowCenterScreen = new Vec2(550,550);
            hands.EnterPlayerCode("11",new Dictionary<char,Vec2> { ['1'] = Vec2.Zero },0);
            Assert.True(manager.Tick(s,null).Outputs[(int)InputChannel.Use].Pressed);
            m.HandClicking = true;
            manager.Tick(s,null);
            m.HandClicking = false;
            Assert.False(manager.Tick(s,null).Outputs[(int)InputChannel.Use].Pressed);
            Assert.False(hands.Running);
        }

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
