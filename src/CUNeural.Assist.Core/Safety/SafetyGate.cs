using System;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Safety
{
    /// <summary>Reasons all automatic input is released (specification section 8). Flags may combine.</summary>
    [Flags]
    public enum InhibitReason
    {
        None = 0,
        Disabled = 1 << 0,
        LevelOff = 1 << 1,
        EmergencyStop = 1 << 2,
        StateUnreadable = 1 << 3,
        Paused = 1 << 4,
        MenuOrTextEntry = 1 << 5,
        Dead = 1 << 6,
        Online = 1 << 7,
        NoFocus = 1 << 8,
        ModuleError = 1 << 9,
    }

    /// <summary>
    /// Latched emergency stop. Once engaged it stays engaged until the player explicitly
    /// toggles it off again; nothing else (not even a config reload) clears it.
    /// </summary>
    public sealed class EmergencyStop
    {
        public bool Engaged { get; private set; }
        public double EngagedAt { get; private set; } = double.NaN;
        public string Cause { get; private set; } = string.Empty;

        public void Engage(double now, string cause)
        {
            if (Engaged) return;
            Engaged = true;
            EngagedAt = now;
            Cause = cause ?? string.Empty;
        }

        public void Clear()
        {
            Engaged = false;
            EngagedAt = double.NaN;
            Cause = string.Empty;
        }

        public void Toggle(double now, string cause)
        {
            if (Engaged) Clear();
            else Engage(now, cause);
        }
    }

    public static class SafetyGate
    {
        /// <summary>Evaluate every global inhibit condition for this frame.</summary>
        public static InhibitReason Evaluate(GameSnapshot s, AssistConfig cfg, EmergencyStop stop, bool moduleErrorThisFrame)
        {
            var r = InhibitReason.None;
            if (cfg == null || !cfg.Enabled) r |= InhibitReason.Disabled;
            if (cfg != null && cfg.Level == AssistLevel.Off) r |= InhibitReason.LevelOff;
            if (stop != null && stop.Engaged) r |= InhibitReason.EmergencyStop;
            if (moduleErrorThisFrame) r |= InhibitReason.ModuleError;
            if (s == null || !s.Valid)
            {
                r |= InhibitReason.StateUnreadable;
                return r; // other fields are meaningless
            }
            if (s.Paused) r |= InhibitReason.Paused;
            if (s.TextEntryOrMenuOpen) r |= InhibitReason.MenuOrTextEntry;
            if (!s.Alive) r |= InhibitReason.Dead;
            if (s.Online) r |= InhibitReason.Online;
            if (!s.HasFocus) r |= InhibitReason.NoFocus;
            return r;
        }
    }
}
