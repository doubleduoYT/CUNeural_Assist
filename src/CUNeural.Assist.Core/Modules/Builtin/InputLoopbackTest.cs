using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Modules.Builtin
{
    /// <summary>
    /// User-triggered end-to-end check of the input path in the real game: while standing on the
    /// ground it holds "right" for a few frames, then "left" for the same number of frames (net
    /// displacement ≈ 0), and checks that the game's own <c>Body.moveDir.x</c> followed (+1, then −1).
    /// It never runs on its own; <see cref="Trigger"/> must be called (overlay hotkey).
    /// </summary>
    public sealed class InputLoopbackTest : AssistModule
    {
        public const string ModuleId = "input_loopback_test";

        private enum Phase { Idle, Right, Left, Done }

        private Phase _phase = Phase.Idle;
        private int _framesInPhase;
        private int _sawRight;
        private int _sawLeft;

        public int FramesPerPhase { get; set; } = 4;
        public override string Id => ModuleId;
        public override InputPriority Priority => InputPriority.Efficiency;
        public override AssistLevel MinimumLevel => AssistLevel.Minimal;

        public string LastResult { get; private set; } = "not run";
        public bool? LastPassed { get; private set; }
        public bool Running => _phase == Phase.Right || _phase == Phase.Left;

        public void Trigger()
        {
            if (Running) return;
            _phase = Phase.Right;
            _framesInPhase = 0;
            _sawRight = 0;
            _sawLeft = 0;
            LastResult = "running";
            LastPassed = null;
        }

        public override void Tick(GameSnapshot s, ModuleContext ctx)
        {
            if (!Running) return;
            if (!s.Standing || !s.Grounded || s.Climbing || s.Minigame.Active)
            {
                Finish(false, "aborted: must be standing on the ground outside minigames");
                return;
            }
            if (ctx.IsPlayerLocked(InputChannel.MoveX))
            {
                Finish(false, "aborted: player used the movement keys");
                return;
            }
            // The game reads input after this frame's injection, so moveDir reflects the
            // previous frame's request; count observations rather than requiring exact timing.
            if (s.BodyMoveDir.X > 0.5f) _sawRight++;
            if (s.BodyMoveDir.X < -0.5f) _sawLeft++;

            _framesInPhase++;
            if (_phase == Phase.Right)
            {
                if (_framesInPhase > FramesPerPhase)
                {
                    _phase = Phase.Left;
                    _framesInPhase = 1;
                }
            }
            else if (_framesInPhase > FramesPerPhase + 1)
            {
                bool ok = _sawRight >= FramesPerPhase - 1 && _sawLeft >= FramesPerPhase - 1;
                Finish(ok, $"right frames seen {_sawRight}/{FramesPerPhase}, left frames seen {_sawLeft}/{FramesPerPhase}");
                return;
            }
            // In the left phase the frame after the last request only observes (keeps pulses symmetric).
            if (_framesInPhase <= FramesPerPhase)
                ctx.Axis(InputChannel.MoveX, _phase == Phase.Right ? 1f : -1f, "loopback test");
        }

        public override void OnSuspended()
        {
            if (Running) Finish(false, "aborted: assistance was inhibited or the player took over");
        }

        private void Finish(bool passed, string detail)
        {
            _phase = Phase.Done;
            LastPassed = passed;
            LastResult = (passed ? "PASS: " : "FAIL: ") + detail;
        }

        public override string Status => LastResult;
    }
}
