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
        private float disturbance;
        public void Reset() { bias = Vec2.Zero; disturbance = 0; }

        // Velocity is in hand model units (two window units per 60 Hz step).
        public Vec2 Aim(Vec2 target, Vec2 position, Vec2 velocity, float consciousness, float strength, float compensation = 1)
        {
            var error = target - position;
            float gain = consciousness * 0.0025f;
            float response = (4 + 0.3f * strength) * consciousness / 100;
            float damping = MathUtil.Clamp((float)Math.Sqrt(360 / (gain * response)), 6, 24);
            // Adapt only to measured residual motion close to the target.
            float residual = error.Magnitude < 20 ? MathUtil.Clamp01(velocity.Magnitude / 3) : 0;
            disturbance += (residual - disturbance) * 0.12f;
            damping *= 1 + compensation * disturbance * 0.18f;
            // Leaky integral close to target only. Never integrate through saturation.
            bias = error.Magnitude < 18 && velocity.Magnitude < 2
                ? Vec2.ClampMagnitude(bias * 0.95f + error * 0.07f, 10) : Vec2.Zero;
            return MinigameHandModel.ClampToWindow(target + bias * compensation - velocity * damping);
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
        private readonly bool port;
        public CrankTask(bool port) { this.port = port; }
        public string Game => port ? "HGHandCrankMinigame" : "HandCrankMinigame";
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
                Target = radial * (port ? 160 : 412) + new Vec2(-radial.Y, radial.X) * (port ? 64 : 120);
            }
            return true;
        }
    }

    // Hold the angle chosen by the player. Release promptly on observable resistance.
    internal sealed class PickTask : IHandTask
    {
        public string Game => "LockpingMinigame";
        public Vec2 Target { get; }
        public bool Advance() => false;
        private float progress;
        private double lastChange;
        public PickTask(Vec2 position) { Target = position.Normalized * 221; }

        public bool Check(GameSnapshot s, bool pressed)
        {
            var m = s.Minigame;
            if (!m.HasPick || !(m.LockProgress >= 0 && m.LockProgress < 1) ||
                !(s.TimeScale > 0 && s.TimeScale <= 1) || !MathUtil.IsFinite((float)s.GameTime)) return false;
            if (!pressed || m.LockProgress > progress + 0.001f) lastChange = s.GameTime;
            progress = m.LockProgress;
            return s.GameTime >= lastChange && s.GameTime - lastChange < 0.12;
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

        public void HoldPick(Vec2 playerPosition, double now)
        {
            Cancel();
            if (!playerPosition.IsFinite || playerPosition.Y <= 0 || playerPosition.Magnitude < 195 ||
                playerPosition.Magnitude > 247 || double.IsNaN(now) || double.IsInfinity(now)) return;
            task = new PickTask(playerPosition);
            deadline = now + 3;
        }

        public void StartCrank(double now) => StartCrank(now,false);

        public void StartCrank(double now, bool port)
        {
            Cancel();
            if (double.IsInfinity(now) || double.IsNaN(now)) throw new ArgumentException("Invalid clock");
            task = new CrankTask(port);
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

            var pick = task as PickTask;
            if (pick != null && !pick.Check(s,sent)) { Cancel(); return; }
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
            var tremor = ctx.Config.Module("tremor");
            var aim = feedback.Aim(task.Target, m.HandPos, m.HandVelocity, s.Consciousness,
                s.StrengthSkill, tremor.Enabled ? tremor.Strength : 0);
            aim = Vec2.Lerp(m.HandPos, aim, 0.4f + 0.6f * ctx.Strength);
            var screen = MinigameHandModel.WindowToScreen(aim, m.WindowCenterScreen, m.UiScale);
            if (!(screen.X > 0 && screen.Y > 0 && screen.X < s.ScreenWidth && screen.Y < s.ScreenHeight))
            { Cancel(); return; }
            ctx.Pointer(screen, "align active hand");
            if (sent && (crank != null || pick != null)) ctx.Button(InputChannel.Use, true, "hold tool");
            if (!sent && Vec2.Distance(task.Target, m.HandPos) < 3 && m.HandVelocity.Magnitude < 0.4f)
            {
                ctx.Button(InputChannel.Use, true, "minigame press");
                sent = true;
                deadline = ctx.Now + (pick != null ? 2.5 : crank == null ? 0.5 : 5);
            }
        }
    }
}
