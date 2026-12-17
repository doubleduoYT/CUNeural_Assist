using CUNeural.Assist.Core.Config;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Observation;

namespace CUNeural.Assist.Core.Modules
{
    /// <summary>
    /// Base class of every assist module. A module reads the snapshot and submits input requests
    /// through its <see cref="ModuleContext"/>; it must never call game input APIs itself.
    /// </summary>
    public abstract class AssistModule
    {
        /// <summary>Stable snake_case id, also the config section name (e.g. "fall_assist").</summary>
        public abstract string Id { get; }

        /// <summary>Arbitration priority of every request this module submits.</summary>
        public abstract InputPriority Priority { get; }

        /// <summary>Lowest global level at which this module may act.</summary>
        public virtual AssistLevel MinimumLevel => Priority == InputPriority.Survival ? AssistLevel.Minimal : AssistLevel.Smart;

        /// <summary>Called once per frame while the module is enabled and nothing inhibits assistance.</summary>
        public abstract void Tick(GameSnapshot state, ModuleContext ctx);

        /// <summary>
        /// Called when the module stops being ticked (inhibit, disable, level change, fault).
        /// Must reset any internal sequence so that it never resumes mid-action.
        /// </summary>
        public virtual void OnSuspended() { }

        /// <summary>Short human-readable status for the debug overlay.</summary>
        public virtual string Status => string.Empty;
    }

    /// <summary>What a module may do during <see cref="AssistModule.Tick"/>.</summary>
    public sealed class ModuleContext
    {
        private readonly InputArbiter _arbiter;
        private readonly LocomotionGuard _guard;
        private AssistModule _module;

        internal ModuleContext(InputArbiter arbiter, LocomotionGuard guard) { _arbiter = arbiter; _guard = guard; }

        /// <summary>Raised when the locomotion guard refuses a request (module id, channel).</summary>
        internal System.Action<string, InputChannel> LocomotionRefused;

        internal void Bind(AssistModule module, float strength, AssistLevel level, AssistConfig config, double now)
        {
            _module = module;
            Strength = strength;
            Level = level;
            Config = config;
            Now = now;
            SubmittedThisTick = 0;
        }

        /// <summary>Configured strength 0..1 for this module.</summary>
        public float Strength { get; private set; }
        public AssistLevel Level { get; private set; }
        public AssistConfig Config { get; private set; }
        public double Now { get; private set; }
        public int SubmittedThisTick { get; private set; }

        /// <summary>Was this channel locked by recent player input?</summary>
        public bool IsPlayerLocked(InputChannel c) => _arbiter.IsLocked(c, Now);

        private bool Guard(InputChannel c, float value)
        {
            if (_guard.Allow(_module.Id, c, value, Now)) return true;
            LocomotionRefused?.Invoke(_module.Id, c);
            return false;
        }

        public void Axis(InputChannel c, float value, string reason)
        {
            if (!Guard(c, value)) return;
            _arbiter.Submit(new InputRequest(_module.Id, _module.Priority, c, value, Vec2.Zero, reason));
            SubmittedThisTick++;
        }

        public void Button(InputChannel c, bool pressed, string reason)
        {
            if (!Guard(c, pressed ? 1f : 0f)) return;
            _arbiter.Submit(new InputRequest(_module.Id, _module.Priority, c, pressed ? 1f : 0f, Vec2.Zero, reason));
            SubmittedThisTick++;
        }

        public void Pointer(Vec2 screenPoint, string reason)
        {
            _arbiter.Submit(new InputRequest(_module.Id, _module.Priority, InputChannel.Aim, 1f, screenPoint, reason));
            SubmittedThisTick++;
        }
    }
}
