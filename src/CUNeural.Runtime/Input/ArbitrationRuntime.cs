using System;
using System.Collections.Generic;
using CUNeural.Runtime.Observation;
using CUNeural.Runtime.Safety;

namespace CUNeural.Runtime.Input
{
    /// <summary>Outcome of one client tick.</summary>
    public enum ClientTickResult
    {
        Ok,
        /// <summary>The client caught an internal fault this frame (all automatic input is released).</summary>
        Fault,
    }

    /// <summary>
    /// A producer of input requests (CUNeural_Assist's module manager, a CUNeural_Navigator controller, …).
    /// Clients never touch game input: they submit to the shared <see cref="InputArbiter"/>.
    /// </summary>
    public interface IInputClient
    {
        string ClientId { get; }
        /// <summary>Client-level reasons not to run this frame (e.g. switched off). None to run.</summary>
        InhibitReason ClientInhibit { get; }
        ClientTickResult Tick(GameSnapshot state, InputArbiter arbiter, double now);
        /// <summary>Stop any running sequence; called whenever the client is not ticked.</summary>
        void Suspend();
    }

    /// <summary>Reads game state into a snapshot (in-process adapter, mock, replay …).</summary>
    public interface IObservationSource
    {
        void Read(GameSnapshot snapshot);
    }

    /// <summary>Applies resolved outputs to the game and reports what the player touched.</summary>
    public interface IInputBackend
    {
        void ProbePlayer(PlayerActivity activity);
        void Apply(ChannelOutput[] outputs, double now);
        void ReleaseAll(double now);
    }

    public sealed class RuntimeFrame
    {
        public ChannelOutput[] Outputs;
        /// <summary>Global inhibit (applies to every client).</summary>
        public InhibitReason Inhibit;
        public bool Inhibited => Inhibit != InhibitReason.None;
    }

    /// <summary>
    /// One per process: the single arbiter and emergency stop shared by all clients, so that two
    /// CUNeural components can never both drive the same input. Order per frame:
    /// global gate → tick each eligible client (fault-isolated) → resolve once.
    /// </summary>
    public sealed class ArbitrationRuntime
    {
        private static ArbitrationRuntime _shared;
        private static readonly object SharedLock = new object();

        /// <summary>Process-wide instance used by in-game hosts. Tests create their own.</summary>
        public static ArbitrationRuntime Shared
        {
            get
            {
                lock (SharedLock) return _shared ?? (_shared = new ArbitrationRuntime());
            }
        }

        private readonly List<IInputClient> _clients = new List<IInputClient>();
        private readonly HashSet<IInputClient> _running = new HashSet<IInputClient>();
        private readonly HashSet<IInputClient> _faulted = new HashSet<IInputClient>();
        private readonly RuntimeFrame _frame = new RuntimeFrame();

        public InputArbiter Arbiter { get; } = new InputArbiter();
        public EmergencyStop EmergencyStop { get; } = new EmergencyStop();
        public IReadOnlyList<IInputClient> Clients => _clients;

        /// <summary>Raised after each resolve with the frame and the global inhibit.</summary>
        public event Action<RuntimeFrame, GameSnapshot> FrameResolved;
        /// <summary>Raised when a client throws out of Tick (the client is then faulted until cleared).</summary>
        public event Action<IInputClient, Exception> ClientFaulted;

        public void Register(IInputClient client)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            foreach (var c in _clients)
                if (c == client || c.ClientId == client.ClientId)
                    throw new ArgumentException("duplicate client id " + client.ClientId);
            _clients.Add(client);
        }

        public bool Unregister(IInputClient client)
        {
            if (!_clients.Remove(client)) return false;
            SuspendClient(client);
            _faulted.Remove(client);
            Arbiter.DiscardFrom(client.ClientId);
            return true;
        }

        public bool IsFaulted(IInputClient c) => _faulted.Contains(c);
        public void ClearFault(IInputClient c) => _faulted.Remove(c);

        public RuntimeFrame Step(GameSnapshot state, PlayerActivity player)
        {
            double now = state?.UnscaledTime ?? 0;
            var inhibit = SafetyGate.Evaluate(state, EmergencyStop);
            Arbiter.CurrentPlayer = player;
            bool fault = false;

            if (inhibit == InhibitReason.None)
            {
                foreach (var c in _clients)
                {
                    if (_faulted.Contains(c) || c.ClientInhibit != InhibitReason.None)
                    {
                        SuspendClient(c);
                        continue;
                    }
                    try
                    {
                        _running.Add(c);
                        if (c.Tick(state, Arbiter, now) == ClientTickResult.Fault) fault = true;
                    }
                    catch (Exception e)
                    {
                        fault = true;
                        _faulted.Add(c);
                        ClientFaulted?.Invoke(c, e);
                    }
                }
            }

            // A client may engage the stop while earlier requests are pending.
            if (EmergencyStop.Engaged) inhibit |= InhibitReason.EmergencyStop;
            if (inhibit != InhibitReason.None || fault)
            {
                if (fault) inhibit |= InhibitReason.ModuleError;
                foreach (var c in _clients) SuspendClient(c);
            }

            Arbiter.CurrentPlayer = null;
            _frame.Outputs = Arbiter.Resolve(now, player, inhibit != InhibitReason.None);
            _frame.Inhibit = inhibit;
            FrameResolved?.Invoke(_frame, state);
            return _frame;
        }

        private void SuspendClient(IInputClient c)
        {
            if (!_running.Remove(c)) return;
            try { c.Suspend(); }
            catch (Exception e)
            {
                _faulted.Add(c);
                ClientFaulted?.Invoke(c, e);
            }
        }
    }
}
