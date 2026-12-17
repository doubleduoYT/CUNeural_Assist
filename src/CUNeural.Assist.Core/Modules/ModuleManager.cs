using System;
using System.Collections.Generic;
using System.Diagnostics;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Diagnostics;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Safety;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Modules
{
    /// <summary>Result of one assist frame, consumed by an input backend.</summary>
    public sealed class AssistFrame
    {
        public ChannelOutput[] Outputs;
        public InhibitReason Inhibit;
        public bool Inhibited => Inhibit != InhibitReason.None;
    }

    /// <summary>
    /// Owns the modules, the arbiter, the emergency stop and diagnostics, and runs one frame:
    /// gate → tick eligible modules (fault-isolated, timed) → arbitrate → frame output.
    /// A backend applies <see cref="AssistFrame.Outputs"/> and must release every channel whose
    /// output is inactive.
    /// </summary>
    public sealed class ModuleManager
    {
        private readonly List<AssistModule> _modules = new List<AssistModule>();
        private readonly Dictionary<AssistModule, int> _order = new Dictionary<AssistModule, int>();
        private readonly HashSet<string> _running = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _faulted = new HashSet<string>(StringComparer.Ordinal);
        private readonly ModuleContext _ctx;
        private readonly AssistFrame _frame = new AssistFrame();
        private readonly Stopwatch _sw = new Stopwatch();
        private GameSnapshot _current;

        public ModuleManager(AssistConfig config)
        {
            Config = config ?? new AssistConfig();
            Arbiter = new InputArbiter();
            _ctx = new ModuleContext(Arbiter);
            Arbiter.PlayerOverrodeAssist += (c, owner) =>
            {
                Diagnostics.For(owner).PlayerOverrides++;
                Diagnostics.Event(_current, "player_override", owner, c, string.Empty);
            };
        }

        public AssistConfig Config { get; set; }
        public InputArbiter Arbiter { get; }
        public EmergencyStop EmergencyStop { get; } = new EmergencyStop();
        public AssistDiagnostics Diagnostics { get; } = new AssistDiagnostics();
        public IReadOnlyList<AssistModule> Registered => _modules;

        /// <summary>Faults are sticky until <see cref="ClearFault"/> (e.g. from the settings UI).</summary>
        public bool IsFaulted(string id) => _faulted.Contains(id);
        public bool IsRunning(string id) => _running.Contains(id);

        public void Register(AssistModule module)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            foreach (var m in _modules)
                if (m.Id == module.Id) throw new ArgumentException("duplicate module id " + module.Id);
            _order[module] = _order.Count;
            _modules.Add(module);
            // deterministic order: priority first, then registration order
            _modules.Sort((a, b) =>
            {
                int c = a.Priority.CompareTo(b.Priority);
                return c != 0 ? c : _order[a].CompareTo(_order[b]);
            });
            Config.Module(module.Id);
        }

        public void ClearFault(string id) => _faulted.Remove(id);

        /// <summary>Would this module run at the current config, ignoring frame-level inhibits?</summary>
        public bool IsEligible(AssistModule m)
        {
            var s = Config.Module(m.Id);
            return Config.Enabled
                   && Config.Level != AssistLevel.Off
                   && Config.Level >= m.MinimumLevel
                   && s.Enabled && s.Strength > 0f
                   && !_faulted.Contains(m.Id);
        }

        public AssistFrame Tick(GameSnapshot state, PlayerActivity player)
        {
            _sw.Restart();
            _current = state;
            Arbiter.PlayerLockoutSeconds = Config.PlayerOverrideLockoutSeconds;
            double now = state?.UnscaledTime ?? 0;

            var inhibit = SafetyGate.Evaluate(state, Config, EmergencyStop, moduleErrorThisFrame: false);
            bool faultThisFrame = false;

            if (inhibit == InhibitReason.None)
            {
                foreach (var m in _modules)
                {
                    if (!IsEligible(m))
                    {
                        Suspend(m);
                        continue;
                    }
                    var stats = Diagnostics.For(m.Id);
                    _ctx.Bind(m, Config.Module(m.Id).Strength, Config.Level, Config, now);
                    long t0 = _sw.ElapsedTicks;
                    try
                    {
                        m.Tick(state, _ctx);
                        _running.Add(m.Id);
                    }
                    catch (Exception e)
                    {
                        faultThisFrame = true;
                        _faulted.Add(m.Id);
                        stats.Faults++;
                        stats.LastFault = e.GetType().Name + ": " + e.Message;
                        Arbiter.DiscardFrom(m.Id);
                        Diagnostics.Event(state, "module_fault", m.Id, null, stats.LastFault);
                        Suspend(m);
                    }
                    double us = (_sw.ElapsedTicks - t0) * 1e6 / Stopwatch.Frequency;
                    stats.Ticks++;
                    stats.TotalTickMicros += us;
                    if (us > stats.MaxTickMicros) stats.MaxTickMicros = us;
                }
            }
            else
            {
                foreach (var m in _modules) Suspend(m);
            }

            // A fault releases *all* automatic input this frame (spec 8: module error).
            if (faultThisFrame)
            {
                inhibit |= InhibitReason.ModuleError;
                foreach (var m in _modules) Suspend(m);
            }

            _frame.Outputs = Arbiter.Resolve(now, player, inhibit != InhibitReason.None);
            _frame.Inhibit = inhibit;

            foreach (var o in _frame.Outputs)
                if (o.Active) Diagnostics.For(o.Owner).InterventionFrames++;

            _sw.Stop();
            Diagnostics.RecordFrame(inhibit, _sw.ElapsedTicks * 1e6 / Stopwatch.Frequency);
            return _frame;
        }

        private void Suspend(AssistModule m)
        {
            if (!_running.Remove(m.Id)) return;
            try { m.OnSuspended(); }
            catch (Exception e)
            {
                _faulted.Add(m.Id);
                var stats = Diagnostics.For(m.Id);
                stats.Faults++;
                stats.LastFault = "OnSuspended: " + e.GetType().Name + ": " + e.Message;
            }
        }
    }
}
