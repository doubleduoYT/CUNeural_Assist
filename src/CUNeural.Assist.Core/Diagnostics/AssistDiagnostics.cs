using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Safety;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Diagnostics
{
    public sealed class ModuleStats
    {
        public long Ticks;
        /// <summary>Frames in which this module owned at least one channel.</summary>
        public long InterventionFrames;
        /// <summary>Player took over a channel this module owned (candidate wrong intent).</summary>
        public long PlayerOverrides;
        public long Faults;
        public string LastFault = string.Empty;
        public double TotalTickMicros;
        public double MaxTickMicros;
        public double AvgTickMicros => Ticks > 0 ? TotalTickMicros / Ticks : 0;
    }

    /// <summary>
    /// In-memory counters plus an optional CSV event log. Every CSV row carries a
    /// <c>data_source</c> of <c>actual</c> or <c>mock</c>, following CUNeural's metrics rule, so
    /// simulated results can never be passed off as real-game results.
    /// </summary>
    public sealed class AssistDiagnostics : IDisposable
    {
        public static readonly string[] CsvHeader =
            { "data_source", "run_id", "unscaled_time", "frame", "event", "module", "channel", "detail" };

        private readonly Dictionary<string, ModuleStats> _modules = new Dictionary<string, ModuleStats>(StringComparer.Ordinal);
        private readonly Dictionary<InhibitReason, long> _inhibitFrames = new Dictionary<InhibitReason, long>();
        private TextWriter _csv;
        private string _runId = string.Empty;

        public long Frames { get; private set; }
        public long InhibitedFrames { get; private set; }
        public InhibitReason LastInhibit { get; private set; }
        public double LastFrameMicros { get; private set; }
        public double MaxFrameMicros { get; private set; }

        public IReadOnlyDictionary<string, ModuleStats> Modules => _modules;
        public IReadOnlyDictionary<InhibitReason, long> InhibitFramesByReason => _inhibitFrames;

        public ModuleStats For(string moduleId)
        {
            if (!_modules.TryGetValue(moduleId, out var s))
            {
                s = new ModuleStats();
                _modules[moduleId] = s;
            }
            return s;
        }

        /// <summary>Start writing CSV events. Appending requires an identical header.</summary>
        public void OpenCsv(string path, string runId)
        {
            CloseCsv();
            bool exists = File.Exists(path) && new FileInfo(path).Length > 0;
            if (exists)
            {
                string first;
                using (var r = new StreamReader(path)) first = r.ReadLine();
                if (first != string.Join(",", CsvHeader))
                    throw new InvalidDataException("existing CSV has a different header: " + path);
            }
            _csv = new StreamWriter(path, append: true, Encoding.UTF8);
            _runId = runId ?? string.Empty;
            if (!exists) _csv.WriteLine(string.Join(",", CsvHeader));
        }

        public void CloseCsv()
        {
            _csv?.Flush();
            _csv?.Dispose();
            _csv = null;
        }

        public void Dispose() => CloseCsv();

        internal void RecordFrame(InhibitReason inhibit, double micros)
        {
            Frames++;
            LastInhibit = inhibit;
            LastFrameMicros = micros;
            if (micros > MaxFrameMicros) MaxFrameMicros = micros;
            if (inhibit != InhibitReason.None)
            {
                InhibitedFrames++;
                _inhibitFrames.TryGetValue(inhibit, out long n);
                _inhibitFrames[inhibit] = n + 1;
            }
        }

        public void Event(GameSnapshot s, string evt, string module, InputChannel? channel, string detail)
        {
            if (_csv == null) return;
            var src = s != null && s.Source == DataSource.Actual ? "actual" : "mock";
            _csv.WriteLine(string.Join(",",
                src, Esc(_runId),
                (s?.UnscaledTime ?? 0).ToString("0.####", CultureInfo.InvariantCulture),
                (s?.Frame ?? 0).ToString(CultureInfo.InvariantCulture),
                Esc(evt), Esc(module ?? string.Empty), channel?.ToString() ?? string.Empty, Esc(detail ?? string.Empty)));
        }

        public void Flush() => _csv?.Flush();

        private static string Esc(string v)
        {
            if (v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
    }
}
