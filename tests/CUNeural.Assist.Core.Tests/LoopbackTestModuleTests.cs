using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Math;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Modules.Builtin;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    /// <summary>
    /// Drives the loopback module against a fake "game" that copies the previous frame's MoveX output
    /// into Body.moveDir (as the real game does after injection). Mock data only.
    /// </summary>
    public class LoopbackTestModuleTests
    {
        private static string Run(bool gameObeys, bool playerInterferes = false)
        {
            var mgr = new ModuleManager(new AssistConfig { Level = AssistLevel.Minimal });
            var t = new InputLoopbackTest();
            mgr.Register(t);
            t.Trigger();
            float moveDir = 0f;
            for (int frame = 0; frame < 30 && t.Running; frame++)
            {
                var s = Snap.Ok(frame / 60.0, frame);
                s.BodyMoveDir = new Vec2(moveDir, 0);
                var p = new PlayerActivity();
                if (playerInterferes && frame == 3) p[InputChannel.MoveX] = true;
                var f = mgr.Tick(s, p);
                var o = f.Outputs[(int)InputChannel.MoveX];
                moveDir = gameObeys && o.Active ? o.Value : 0f;
            }
            return t.LastResult;
        }

        [Fact]
        public void Passes_WhenGameFollowsInjectedInput() => Assert.StartsWith("PASS", Run(gameObeys: true));

        [Fact]
        public void Fails_WhenInputDoesNotReachTheGame() => Assert.StartsWith("FAIL", Run(gameObeys: false));

        [Fact]
        public void Aborts_WhenPlayerTakesOver() => Assert.Contains("player", Run(gameObeys: true, playerInterferes: true));

        [Fact]
        public void PulsesAreSymmetric()
        {
            var mgr = new ModuleManager(new AssistConfig { Level = AssistLevel.Minimal });
            var t = new InputLoopbackTest();
            mgr.Register(t);
            t.Trigger();
            float sum = 0f, moveDir = 0f;
            for (int frame = 0; frame < 30 && t.Running; frame++)
            {
                var s = Snap.Ok(frame / 60.0, frame);
                s.BodyMoveDir = new Vec2(moveDir, 0);
                var o = mgr.Tick(s, new PlayerActivity()).Outputs[(int)InputChannel.MoveX];
                moveDir = o.Active ? o.Value : 0f;
                sum += moveDir;
            }
            Assert.Equal(0f, sum);
        }

        [Fact]
        public void DoesNothingUntilTriggered()
        {
            var mgr = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            mgr.Register(new InputLoopbackTest());
            var f = mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.All(f.Outputs, o => Assert.False(o.Active));
        }
    }
}
