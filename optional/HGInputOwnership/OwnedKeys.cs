using System;
using System.Collections.Generic;
using CUNeural.Runtime.Input;

namespace CUNeural.Optional
{
    // Main-thread bridge. The callback must write the original, unwrapped key flag.
    public sealed class OwnedKeys<TKey> : IDisposable
    {
        private sealed class Holds
        {
            public readonly HashSet<string> Players = new HashSet<string>();
            public readonly HashSet<string> Automatic = new HashSet<string>();
            public bool Dirty;
            public bool Down => Players.Count + Automatic.Count != 0;
        }

        private readonly Dictionary<TKey, Holds> keys = new Dictionary<TKey, Holds>();
        private readonly Action<TKey, bool> write;
        private readonly ArbitrationRuntime runtime;
        private bool disposed;

        public OwnedKeys(ArbitrationRuntime runtime, Action<TKey, bool> write)
        {
            this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            this.write = write ?? throw new ArgumentNullException(nameof(write));
            runtime.FrameResolved += OnFrame;
        }

        public void Set(TKey key, string owner, bool player, bool down)
        {
            if (disposed) throw new ObjectDisposedException(nameof(OwnedKeys<TKey>));
            if (string.IsNullOrEmpty(owner)) throw new ArgumentException(nameof(owner));
            if (!keys.TryGetValue(key, out var h)) keys.Add(key, h = new Holds());
            bool before = h.Down;
            var owners = player ? h.Players : h.Automatic;
            if (down && (player || !runtime.EmergencyStop.Engaged)) owners.Add(owner);
            else owners.Remove(owner);
            Sync(key, h, before);
        }

        private void Sync(TKey key, Holds h, bool before)
        {
            if (!h.Dirty && before == h.Down) return;
            h.Dirty = true;
            write(key, h.Down);
            h.Dirty = false;
        }

        private void OnFrame(RuntimeFrame frame, Runtime.Observation.GameSnapshot state)
        {
            if (frame.Inhibited) ReleaseAutomatic();
        }

        public void ReleaseAutomatic()
        {
            var errors = new List<Exception>();
            foreach (var item in keys)
            {
                var h = item.Value;
                bool before = h.Down;
                h.Automatic.Clear();
                try { Sync(item.Key, h, before); }
                catch (Exception e) { errors.Add(e); }
            }
            if (errors.Count > 0) throw new AggregateException(errors);
        }

        public void Dispose()
        {
            if (disposed) return;
            ReleaseAutomatic();
            runtime.FrameResolved -= OnFrame;
            disposed = true;
        }
    }
}
