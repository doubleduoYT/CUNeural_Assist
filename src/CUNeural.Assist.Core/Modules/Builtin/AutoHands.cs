using System;
using System.Collections.Generic;
using CUNeural.Assist.Core.Config;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Physics;

namespace CUNeural.Assist.Core.Modules.Builtin
{
    public sealed class TremorCompensation
    {
        private Vec2 bias;
        public void Reset() => bias = Vec2.Zero;

        // Velocity is in hand model units (two window units per 60 Hz step).
        public Vec2 Aim(Vec2 target, Vec2 position, Vec2 velocity, float consciousness, float strength)
        {
            var error = target - position;
            float gain = consciousness * 0.0025f;
            float response = (4 + 0.3f * strength) * consciousness / 100;
            float damping = MathUtil.Clamp((float)Math.Sqrt(360 / (gain * response)), 6, 24);
            // Leaky integral close to target only. Never integrate through saturation.
            bias = error.Magnitude < 18 && velocity.Magnitude < 2
                ? Vec2.ClampMagnitude(bias * 0.95f + error * 0.07f, 10) : Vec2.Zero;
            return MinigameHandModel.ClampToWindow(target + bias - velocity * damping);
        }
    }

    internal interface IHandTask
    {
        string Game { get; }
        Vec2 Target { get; }
        bool Advance();
    }

    // Only explicit player input and visible, calibrated button centres. No answer lookup.
    internal sealed class KeypadTask : IHandTask
    {
        private readonly Vec2[] targets;
        private int index;
        public string Game => "KeypadMinigame";
        public Vec2 Target => targets[index];
        public bool Advance() => ++index < targets.Length;

        public KeypadTask(string code, IReadOnlyDictionary<char, Vec2> centres)
        {
            if (string.IsNullOrEmpty(code) || centres == null) throw new ArgumentException("Missing code or layout");
            targets = new Vec2[code.Length];
            for (int i = 0; i < code.Length; ++i)
                if (code[i] < '0' || code[i] > '9' || !centres.TryGetValue(code[i], out targets[i]) ||
                    !targets[i].IsFinite || !targets[i].Equals(MinigameHandModel.ClampToWindow(targets[i])))
                    throw new ArgumentException("Invalid digit or layout");
        }
    }

    internal sealed class CrankTask : IHandTask
    {
        public string Game => "HandCrankMinigame";
        public Vec2 Target { get; private set; }
        public bool Advance() => false; // any release ends this hold

        public bool Track(GameSnapshot s, bool held)
        {
            var m = s.Minigame;
            if (!(s.Stamina > 20 && m.CrankCharge >= 0 && m.CrankCharge < 0.995f) ||
                !m.CrankHandle.IsFinite || m.CrankHandle.Magnitude < 1) return false;
            Target = m.CrankHandle;
            if (held)
            {
                // A short tangential lead keeps the same rotation direction without a timed script.
                var radial = m.HandPos.Normalized;
                if (radial.SqrMagnitude < 0.9f) return false;
                Target = radial * 412 + new Vec2(-radial.Y, radial.X) * 120;
            }
            return true;
        }
    }

    public sealed class AutoHands : AssistModule
    {
        public override string Id => "auto_hands";
        public override InputPriority Priority => InputPriority.Interaction;
        public override AssistLevel MinimumLevel => AssistLevel.Full;
        private readonly TremorCompensation feedback = new TremorCompensation();
        private IHandTask task;
        private bool sent, observed;
        private int expected;
        private double deadline;
        public bool Running => task != null;
        public void Cancel()
        {
            task = null;
            expected = 0;
            sent = observed = false;
            feedback.Reset();
        }
        public override void OnSuspended() => Cancel();

        public void StartCrank(double now)
        {
            Cancel();
            if (double.IsInfinity(now) || double.IsNaN(now)) throw new ArgumentException("Invalid clock");
            task = new CrankTask();
            deadline = now + 4;
        }

        public void EnterPlayerCode(string code, IReadOnlyDictionary<char, Vec2> visibleCentres, double now)
        {
            Cancel();
            if (double.IsInfinity(now) || double.IsNaN(now)) throw new ArgumentException("Invalid clock");
            task = new KeypadTask(code, visibleCentres);
            deadline = now + 4;
        }

        public override void Tick(GameSnapshot s, ModuleContext ctx)
        {
            if (!Running) return;
            var m = s.Minigame;
            if (!s.Conscious || m == null || !m.Active || m.TypeName != task.Game ||
                ctx.Now >= deadline || !m.HandPos.IsFinite || !m.HandVelocity.IsFinite ||
                !(m.UiScale > 0) || !(s.Consciousness > 0) || !MathUtil.IsFinite(s.StrengthSkill) ||
                !m.WindowCenterScreen.IsFinite || (m.HandClicking && !sent))
            { Cancel(); return; }
            foreach (var channel in InputChannels.All)
                if (ctx.IsPlayerLocked(channel)) { Cancel(); return; }

            var crank = task as CrankTask;
            if (crank != null && !crank.Track(s, sent && m.HandClicking)) { Cancel(); return; }
            if (crank == null && m.KeypadLength >= 0 && !sent && m.KeypadLength != expected)
            { Cancel(); return; }
            // Require the normal press and release observations before advancing, even for repeats.
            if (sent && m.HandClicking) observed = true;
            if (observed && !m.HandClicking)
            {
                expected++;
                if ((m.KeypadLength >= 0 && m.KeypadLength != expected) || !task.Advance()) { Cancel(); return; }
                feedback.Reset();
                sent = observed = false;
                deadline = ctx.Now + 4;
            }
            var aim = feedback.Aim(task.Target, m.HandPos, m.HandVelocity, s.Consciousness, s.StrengthSkill);
            var screen = MinigameHandModel.WindowToScreen(aim, m.WindowCenterScreen, m.UiScale);
            if (!(screen.X > 0 && screen.Y > 0 && screen.X < s.ScreenWidth && screen.Y < s.ScreenHeight))
            { Cancel(); return; }
            ctx.Pointer(screen, crank == null ? "keypad alignment" : "crank alignment");
            if (sent && crank != null) ctx.Button(InputChannel.Use, true, "hold crank");
            if (!sent && Vec2.Distance(task.Target, m.HandPos) < 3 && m.HandVelocity.Magnitude < 0.4f)
            {
                ctx.Button(InputChannel.Use, true, crank == null ? "keypad press" : "grasp crank");
                sent = true;
                deadline = ctx.Now + (crank == null ? 0.5 : 5);
            }
        }
    }
}
