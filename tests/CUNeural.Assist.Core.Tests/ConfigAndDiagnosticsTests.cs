using System.Collections.Generic;
using System.IO;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Diagnostics;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.State;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class ConfigTests
    {
        [Fact]
        public void Defaults_AreConservative()
        {
            var c = new AssistConfig();
            Assert.Equal(AssistLevel.Minimal, c.Level);
            Assert.False(c.AllowMedicalAutoUse);
            Assert.False(c.AllowIrreversibleProcedures);
            Assert.False(c.DebugOverlay);
            Assert.Equal("F10", c.EmergencyStopKey);
            Assert.Equal("F11", c.DebugOverlayKey);
        }

        [Fact]
        public void RoundTrip_PreservesValues()
        {
            var c = new AssistConfig { Level = AssistLevel.Smart, PlayerOverrideLockoutSeconds = 0.75f, DebugOverlay = true };
            c.Module("fall_assist").Strength = 0.8f;
            c.Module("mining_assist").Enabled = false;
            var warnings = new List<string>();
            var r = AssistConfig.FromIni(c.ToIni(), warnings);
            Assert.Empty(warnings);
            Assert.Equal(AssistLevel.Smart, r.Level);
            Assert.Equal(0.75f, r.PlayerOverrideLockoutSeconds);
            Assert.True(r.DebugOverlay);
            Assert.Equal(0.8f, r.Module("fall_assist").Strength, 4);
            Assert.False(r.Module("mining_assist").Enabled);
        }

        [Fact]
        public void InvalidValues_FallBackWithWarnings_NeverThrow()
        {
            var w = new List<string>();
            var c = AssistConfig.FromIni(
                "[global]\nlevel=Turbo\nenabled=maybe\noverride_lockout_seconds=99\nmystery=1\n" +
                "[module.fall_assist]\nstrength=150\nenabled=no\n[module.mining_assist]\nstrength=abc\n" +
                "garbage line\n", w);
            Assert.Equal(AssistLevel.Minimal, c.Level);
            Assert.True(c.Enabled);
            Assert.Equal(5f, c.PlayerOverrideLockoutSeconds);
            Assert.Equal(1f, c.Module("fall_assist").Strength);
            Assert.False(c.Module("fall_assist").Enabled);
            Assert.Equal(1f, c.Module("mining_assist").Strength);
            Assert.Equal(7, w.Count);
        }

        [Fact]
        public void ShippedExampleConfig_ParsesWithoutWarnings()
        {
            string dir = System.AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "config", "assist.example.ini")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            var w = new List<string>();
            var c = AssistConfig.FromIni(File.ReadAllText(Path.Combine(dir, "config", "assist.example.ini")), w);
            Assert.Empty(w);
            Assert.Equal(AssistLevel.Minimal, c.Level);
            Assert.Equal("F10", c.EmergencyStopKey);
        }

        [Fact]
        public void SaveAndLoad_File()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cna_cfg_" + System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "assist.ini");
            var c = new AssistConfig { Level = AssistLevel.Full };
            c.Save(path);
            c.Level = AssistLevel.Smart;
            c.Save(path); // overwrite works
            Assert.Equal(AssistLevel.Smart, AssistConfig.LoadOrDefault(path).Level);
            Assert.False(File.Exists(path + ".tmp"));
            Assert.Equal(AssistLevel.Minimal, AssistConfig.LoadOrDefault(Path.Combine(dir, "missing.ini")).Level);
            Directory.Delete(dir, true);
        }
    }

    public class DiagnosticsTests
    {
        [Fact]
        public void Csv_HasDataSourceColumn_AndRefusesMismatchedHeader()
        {
            string path = Path.Combine(Path.GetTempPath(), "cna_diag_" + System.Guid.NewGuid().ToString("N") + ".csv");
            using (var d = new AssistDiagnostics())
            {
                d.OpenCsv(path, "run1");
                d.Event(new GameSnapshot { Source = DataSource.Actual, Frame = 3 }, "grab", "fall_assist", InputChannel.MoveY, "a,b");
                d.Event(new GameSnapshot { Source = DataSource.Mock }, "x", "m", null, "");
            }
            var lines = File.ReadAllLines(path);
            Assert.Equal(string.Join(",", AssistDiagnostics.CsvHeader), lines[0]);
            Assert.StartsWith("actual,run1,", lines[1]);
            Assert.EndsWith("\"a,b\"", lines[1]);
            Assert.StartsWith("mock,", lines[2]);

            using (var d = new AssistDiagnostics()) d.OpenCsv(path, "run2"); // same header: append ok
            File.WriteAllText(path, "other,header\n");
            using (var d = new AssistDiagnostics())
                Assert.Throws<InvalidDataException>(() => d.OpenCsv(path, "run3"));
            File.Delete(path);
        }
    }
}
