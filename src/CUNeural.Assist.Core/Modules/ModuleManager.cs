using System;
using System.Collections.Generic;
using System.Diagnostics;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Diagnostics;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Safety;

namespace CUNeural.Assist.Core.Modules
{
    /// <summary>Result of one assist frame, consumed by an input backend.</summary>
    public sealed class AssistFrame
    {
        public ChannelOutput[] Outputs;
        /// <summary>Global inhibit plus Assist's own (disabled / level off).</summary>
        public InhibitReason Inhibit;
        /// <summary>Global inhibit only: when set, the backend must release every channel.</summary>
        public InhibitReason GlobalInhibit;
        public bool Inhibited => Inhibit != InhibitReason.None;
    }

    /// <summary>
    /// CUNeural_Assist's client of the shared <see cref="ArbitrationRuntime"/>: owns the modules,
    /// ticks them fault-isolated and timed, enforces the locomotion guard and records diagnostics.
    /// The runtime (shared with CUNeural_Navigator when both run) owns the arbiter and the emergency stop.
    /// </summary>
    public sealed class ModuleManager : IInputClient, IDisposable
    {
        public const string AssistClientId = "cuneural_assist";

        private readonly List<AssistModule> _modules = new List<AssistModule>();
        private readonly Dictionary<AssistModule, int> _order = new Dictionary<AssistModule, int>();
        private readonly HashSet<string> _running = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _faulted = new HashSet<string>(StringComparer.Ordinal);
        private readonly ModuleContext _ctx;
        private readonly AssistFrame _frame = new AssistFrame();
        private readonly Stopwatch _sw = new Stopwatch();
        private GameSnapshot _current;
        private readonly string[] _owners = new string[InputChannels.Count];

        /// <param name="runtime">Shared runtime; null creates a private one (tests, single-client hosts).</param>
        public ModuleManager(AssistConfig config, ArbitrationRuntime runtime = null)
        {
            Config = config ?? new AssistConfig();
            Runtime = runtime ?? new ArbitrationRuntime();
            _ctx = new ModuleContext(Runtime.Arbiter, Guard);
            _ctx.LocomotionRefused = (id, c) => Diagnostics.Event(_current, "locomotion_guard", id, c, "hold limit");
            Runtime.Register(this);
            Runtime.Arbiter.PlayerOverrodeAssist += OnOverride;
        }

        private void OnOverride(InputChannel c, string owner)
        {
            if (!Owns(owner)) return;
            Diagnostics.For(owner).PlayerOverrides++;
            Diagnostics.Event(_current, "player_override", owner, c, string.Empty);
        }

        public void Dispose()
        {
            Runtime.Arbiter.PlayerOverrodeAssist -= OnOverride;
            Runtime.Unregister(this);
            Diagnostics.CloseCsv();
        }

        public string ClientId => AssistClientId;
        public AssistConfig Config { get; set; }
        public ArbitrationRuntime Runtime { get; }
        public InputArbiter Arbiter => Runtime.Arbiter;
        public EmergencyStop EmergencyStop => Runtime.EmergencyStop;
        public AssistDiagnostics Diagnostics { get; } = new AssistDiagnostics();
        public LocomotionGuard Guard { get; } = new LocomotionGuard();
        public IReadOnlyList<AssistModule> Registered => _modules;

        public InhibitReason ClientInhibit
        {
            get
            {
                var r = InhibitReason.None;
                if (Config == null || !Config.Enabled) r |= InhibitReason.Disabled;
                if (Config != null && Config.Level == AssistLevel.Off) r |= InhibitReason.LevelOff;
                return r;
            }
        }

        /// <summary>Faults are sticky until <see cref="ClearFault"/> (e.g. from the settings UI).</summary>
        public bool IsFaulted(string id) => _faulted.Contains(id);
        public bool IsRunning(string id) => _running.Contains(id);

        private bool Owns(string moduleId)
        {
            foreach (var m in _modules) if (m.Id == moduleId) return true;
            return false;
        }

        public void Register(AssistModule module)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            if (module.Priority == InputPriority.Navigation)
                throw new ArgumentException("Navigation priority is reserved for CUNeural_Navigator: " + module.Id);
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

        /// <summary>
        /// Run one full runtime frame (all clients of the runtime) and return Assist's view of it.
        /// Hosts that share the runtime with other clients must call this — or
        /// <see cref="ArbitrationRuntime.Step"/> — exactly once per frame.
        /// </summary>
        public AssistFrame Tick(GameSnapshot state, PlayerActivity player)
        {
            _sw.Restart();
            _current = state;
            Runtime.Arbiter.PlayerLockoutSeconds = Config.PlayerOverrideLockoutSeconds;
            var rf = Runtime.Step(state, player);
            _frame.Outputs = rf.Outputs;
            _frame.GlobalInhibit = rf.Inhibit;
            _frame.Inhibit = rf.Inhibit | ClientInhibit;
            foreach (var o in _frame.Outputs)
                if (o.Active && Owns(o.Owner)) Diagnostics.For(o.Owner).InterventionFrames++;
            if (Config.DiagnosticsCsv)
            {
                if (Diagnostics.LastInhibit != _frame.Inhibit)
                    Diagnostics.Event(state, "gate", ClientId, null, _frame.Inhibit.ToString());
                for (int i = 0; i < _owners.Length; i++)
                {
                    var output = _frame.Outputs[i];
                    if (_owners[i] == output.Owner) continue;
                    if (_owners[i] != null)
                        Diagnostics.Event(state, "release", _owners[i], (InputChannel)i, string.Empty);
                    _owners[i] = output.Owner;
                    if (output.Active)
                        Diagnostics.Event(state, "acquire", output.Owner, (InputChannel)i, output.Priority.ToString());
                }
                if (Diagnostics.Frames % 60 == 0) Diagnostics.Flush();
            }
            _sw.Stop();
            Diagnostics.RecordFrame(_frame.Inhibit, _sw.ElapsedTicks * 1e6 / Stopwatch.Frequency);
            return _frame;
        }

        ClientTickResult IInputClient.Tick(GameSnapshot state, InputArbiter arbiter, double now)
        {
            _current = state;
            bool faultThisFrame = false;
            foreach (var m in _modules)
            {
                if (!IsEligible(m))
                {
                    Suspend(m);
                    continue;
                }
                var stats = Diagnostics.For(m.Id);
                _ctx.Bind(m, Config.Module(m.Id).Strength, Config.Level, Config, now);
                long t0 = Stopwatch.GetTimestamp();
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
                    arbiter.DiscardFrom(m.Id);
                    Diagnostics.Event(state, "module_fault", m.Id, null, stats.LastFault);
                    Suspend(m);
                }
                double us = (Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency;
                stats.Ticks++;
                stats.TotalTickMicros += us;
                if (us > stats.MaxTickMicros) stats.MaxTickMicros = us;
            }
            // A fault releases *all* automatic input this frame (spec 8: module error).
            return faultThisFrame ? ClientTickResult.Fault : ClientTickResult.Ok;
        }

        void IInputClient.Suspend()
        {
            foreach (var m in _modules) Suspend(m);
        }

        private void Suspend(AssistModule m)
        {
            if (!_running.Remove(m.Id)) return;
            Guard.Reset(m.Id);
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
