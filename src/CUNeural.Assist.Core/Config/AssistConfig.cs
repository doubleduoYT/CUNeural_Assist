using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CUNeural.Assist.Core.Config
{
    /// <summary>Global assistance level (specification section 4).</summary>
    public enum AssistLevel
    {
        /// <summary>Every assist module is off.</summary>
        Off = 0,
        /// <summary>Only survival/emergency modules may act.</summary>
        Minimal = 1,
        /// <summary>Intent-based assistance.</summary>
        Smart = 2,
        /// <summary>Active automation within the enabled modules (never navigation).</summary>
        Full = 3,
    }

    public sealed class ModuleSettings
    {
        public bool Enabled = true;
        /// <summary>0..1 (stored as 0..100 % in the file).</summary>
        public float Strength = 1f;
    }

    /// <summary>
    /// User settings, stored locally as a small INI file (no network, no JSON dependency so the same
    /// code runs in Unity and in tests). Unknown keys are reported as warnings and ignored; invalid
    /// values fall back to defaults with a warning, never throw.
    /// </summary>
    public sealed class AssistConfig
    {
        public bool Enabled = true;
        public AssistLevel Level = AssistLevel.Minimal;
        public float PlayerOverrideLockoutSeconds = 0.5f;
        /// <summary>Unity KeyCode name of the emergency stop toggle.</summary>
        public string EmergencyStopKey = "F10";
        /// <summary>Unity KeyCode name that toggles the debug overlay.</summary>
        public string DebugOverlayKey = "F11";
        public bool DebugOverlay;
        /// <summary>Never auto-consume medical items unless the player opts in (spec 3.7).</summary>
        public bool AllowMedicalAutoUse;
        /// <summary>Irreversible procedures (amputation) need explicit opt-in.</summary>
        public bool AllowIrreversibleProcedures;
        /// <summary>Write diagnostic events to CSV in the local data folder.</summary>
        public bool DiagnosticsCsv;
        public string Language = "auto";

        private readonly Dictionary<string, ModuleSettings> _modules = new Dictionary<string, ModuleSettings>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, ModuleSettings> Modules => _modules;

        public ModuleSettings Module(string id)
        {
            if (!_modules.TryGetValue(id, out var s))
            {
                s = new ModuleSettings();
                _modules[id] = s;
            }
            return s;
        }

        // ------------------------------------------------------------------ serialization

        public string ToIni()
        {
            var sb = new StringBuilder();
            sb.AppendLine("; CUNeural_Assist settings (local only)");
            sb.AppendLine("[global]");
            sb.AppendLine("enabled=" + B(Enabled));
            sb.AppendLine("level=" + Level);
            sb.AppendLine("language=" + Language);
            sb.AppendLine("override_lockout_seconds=" + F(PlayerOverrideLockoutSeconds));
            sb.AppendLine("emergency_stop_key=" + EmergencyStopKey);
            sb.AppendLine("debug_overlay_key=" + DebugOverlayKey);
            sb.AppendLine("debug_overlay=" + B(DebugOverlay));
            sb.AppendLine("allow_medical_auto_use=" + B(AllowMedicalAutoUse));
            sb.AppendLine("allow_irreversible_procedures=" + B(AllowIrreversibleProcedures));
            sb.AppendLine("diagnostics_csv=" + B(DiagnosticsCsv));
            var ids = new List<string>(_modules.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var m = _modules[id];
                sb.AppendLine();
                sb.AppendLine("[module." + id + "]");
                sb.AppendLine("enabled=" + B(m.Enabled));
                sb.AppendLine("strength=" + F((float)System.Math.Round(m.Strength * 100f, 2)));
            }
            return sb.ToString();
        }

        public static AssistConfig FromIni(string text, IList<string> warnings = null)
        {
            var cfg = new AssistConfig();
            string section = string.Empty;
            int lineNo = 0;
            using (var reader = new StringReader(text ?? string.Empty))
            {
                string raw;
                while ((raw = reader.ReadLine()) != null)
                {
                    lineNo++;
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                    if (line[0] == '[' && line[line.Length - 1] == ']')
                    {
                        section = line.Substring(1, line.Length - 2).Trim();
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) { Warn(warnings, lineNo, "not key=value"); continue; }
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    if (section == "global") cfg.ApplyGlobal(key, val, lineNo, warnings);
                    else if (section.StartsWith("module.", StringComparison.Ordinal) && section.Length > 7)
                        cfg.ApplyModule(section.Substring(7), key, val, lineNo, warnings);
                    else Warn(warnings, lineNo, "key outside known section");
                }
            }
            return cfg;
        }

        public static AssistConfig LoadOrDefault(string path, IList<string> warnings = null)
        {
            try
            {
                if (File.Exists(path)) return FromIni(File.ReadAllText(path), warnings);
            }
            catch (Exception e)
            {
                warnings?.Add("could not read config: " + e.Message);
            }
            return new AssistConfig();
        }

        /// <summary>Atomic save (write temp, then replace).</summary>
        public void Save(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, ToIni());
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        private void ApplyGlobal(string key, string val, int lineNo, IList<string> w)
        {
            switch (key)
            {
                case "enabled": Enabled = ParseBool(val, Enabled, lineNo, w); break;
                case "language": Language = val == "ko" || val == "en" ? val : "auto"; break;
                case "level":
                    if (Enum.TryParse(val, true, out AssistLevel lvl) && Enum.IsDefined(typeof(AssistLevel), lvl)) Level = lvl;
                    else Warn(w, lineNo, "invalid level '" + val + "'");
                    break;
                case "override_lockout_seconds":
                    PlayerOverrideLockoutSeconds = ParseFloat(val, PlayerOverrideLockoutSeconds, 0f, 5f, lineNo, w);
                    break;
                case "emergency_stop_key": EmergencyStopKey = NonEmpty(val, EmergencyStopKey, lineNo, w); break;
                case "debug_overlay_key": DebugOverlayKey = NonEmpty(val, DebugOverlayKey, lineNo, w); break;
                case "debug_overlay": DebugOverlay = ParseBool(val, DebugOverlay, lineNo, w); break;
                case "allow_medical_auto_use": AllowMedicalAutoUse = ParseBool(val, AllowMedicalAutoUse, lineNo, w); break;
                case "allow_irreversible_procedures": AllowIrreversibleProcedures = ParseBool(val, AllowIrreversibleProcedures, lineNo, w); break;
                case "diagnostics_csv": DiagnosticsCsv = ParseBool(val, DiagnosticsCsv, lineNo, w); break;
                default: Warn(w, lineNo, "unknown key '" + key + "'"); break;
            }
        }

        private void ApplyModule(string id, string key, string val, int lineNo, IList<string> w)
        {
            var m = Module(id);
            switch (key)
            {
                case "enabled": m.Enabled = ParseBool(val, m.Enabled, lineNo, w); break;
                case "strength": m.Strength = ParseFloat(val, m.Strength * 100f, 0f, 100f, lineNo, w) / 100f; break;
                default: Warn(w, lineNo, "unknown module key '" + key + "'"); break;
            }
        }

        private static string B(bool b) => b ? "true" : "false";
        private static string F(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);

        private static bool ParseBool(string v, bool fallback, int line, IList<string> w)
        {
            switch (v.ToLowerInvariant())
            {
                case "true": case "1": case "yes": case "on": return true;
                case "false": case "0": case "no": case "off": return false;
            }
            Warn(w, line, "invalid bool '" + v + "'");
            return fallback;
        }

        private static float ParseFloat(string v, float fallback, float lo, float hi, int line, IList<string> w)
        {
            if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) && !float.IsInfinity(f))
            {
                if (f < lo || f > hi) Warn(w, line, "value " + v + " clamped to [" + lo + ", " + hi + "]");
                return f < lo ? lo : (f > hi ? hi : f);
            }
            Warn(w, line, "invalid number '" + v + "'");
            return fallback;
        }

        private static string NonEmpty(string v, string fallback, int line, IList<string> w)
        {
            if (!string.IsNullOrWhiteSpace(v)) return v;
            Warn(w, line, "empty value");
            return fallback;
        }

        private static void Warn(IList<string> w, int line, string msg) => w?.Add("line " + line + ": " + msg);
    }
}
