using System;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.Safety;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class ModuleManagerTests
    {
        private static (ModuleManager mgr, FakeModule survival, FakeModule physical) Setup(AssistLevel level)
        {
            var mgr = new ModuleManager(new AssistConfig { Level = level });
            var s = new FakeModule("fall_assist", InputPriority.Survival);
            var p = new FakeModule("mining_assist", InputPriority.Physical);
            s.OnTick = (st, c) => c.Axis(InputChannel.MoveY, 1f, "grab");
            p.OnTick = (st, c) => c.Axis(InputChannel.MoveX, -1f, "brake");
            mgr.Register(p);
            mgr.Register(s);
            return (mgr, s, p);
        }

        [Fact]
        public void MinimalLevel_RunsOnlySurvivalModules()
        {
            var (mgr, s, p) = Setup(AssistLevel.Minimal);
            var f = mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.Equal(1, s.Ticks);
            Assert.Equal(0, p.Ticks);
            Assert.True(f.Outputs[(int)InputChannel.MoveY].Active);
            Assert.False(f.Outputs[(int)InputChannel.MoveX].Active);
        }

        [Fact]
        public void SmartLevel_RunsBoth_InPriorityOrder()
        {
            var (mgr, s, p) = Setup(AssistLevel.Smart);
            var order = new System.Collections.Generic.List<string>();
            s.OnTick = (st, c) => order.Add(s.Id);
            p.OnTick = (st, c) => order.Add(p.Id);
            mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.Equal(new[] { "fall_assist", "mining_assist" }, order);
            Assert.Equal(new[] { "fall_assist", "mining_assist" }, new[] { mgr.Registered[0].Id, mgr.Registered[1].Id });
        }

        [Fact]
        public void OffLevel_AndDisabled_InhibitEverything()
        {
            var (mgr, s, _) = Setup(AssistLevel.Off);
            var f = mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.LevelOff));
            Assert.Equal(0, s.Ticks);

            mgr.Config.Level = AssistLevel.Full;
            mgr.Config.Enabled = false;
            f = mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.Disabled));
            Assert.All(f.Outputs, o => Assert.False(o.Active));
        }

        [Fact]
        public void PerModuleEnableAndStrength_AreRespected()
        {
            var (mgr, s, p) = Setup(AssistLevel.Full);
            mgr.Config.Module("mining_assist").Enabled = false;
            mgr.Config.Module("fall_assist").Strength = 0.4f;
            mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.Equal(0, p.Ticks);
            Assert.Equal(0.4f, s.LastStrength);

            mgr.Config.Module("fall_assist").Strength = 0f; // 0 % means off
            mgr.Tick(Snap.Ok(1), new PlayerActivity());
            Assert.Equal(1, s.Ticks);
            Assert.Equal(1, s.Suspensions);
        }

        [Theory]
        [InlineData("paused")]
        [InlineData("menu")]
        [InlineData("dead")]
        [InlineData("invalid")]
        [InlineData("online")]
        [InlineData("focus")]
        public void SnapshotGates_SuspendModules_AndReleaseInput(string gate)
        {
            var (mgr, s, _) = Setup(AssistLevel.Full);
            Assert.True(mgr.Tick(Snap.Ok(0), new PlayerActivity()).Outputs[(int)InputChannel.MoveY].Active);
            var st = Snap.Ok(0.016, 1);
            switch (gate)
            {
                case "paused": st.Paused = true; break;
                case "menu": st.TextEntryOrMenuOpen = true; break;
                case "dead": st.Alive = false; break;
                case "invalid": st.Valid = false; break;
                case "online": st.Online = true; break;
                case "focus": st.HasFocus = false; break;
            }
            var f = mgr.Tick(st, new PlayerActivity());
            Assert.True(f.Inhibited);
            Assert.All(f.Outputs, o => Assert.False(o.Active));
            Assert.Equal(1, s.Suspensions);
            Assert.Equal(1, s.Ticks);
        }

        [Fact]
        public void EmergencyStop_IsLatched_UntilToggledOff()
        {
            var (mgr, s, _) = Setup(AssistLevel.Full);
            mgr.EmergencyStop.Engage(0, "hotkey");
            for (int i = 0; i < 3; i++)
            {
                var f = mgr.Tick(Snap.Ok(i), new PlayerActivity());
                Assert.True(f.Inhibit.HasFlag(InhibitReason.EmergencyStop));
            }
            mgr.Config = AssistConfig.FromIni("[global]\nlevel=Full\n"); // reloading config does not clear it
            Assert.True(mgr.Tick(Snap.Ok(4), new PlayerActivity()).Inhibited);
            mgr.EmergencyStop.Toggle(5, "hotkey");
            Assert.False(mgr.Tick(Snap.Ok(5), new PlayerActivity()).Inhibited);
            Assert.Equal(1, s.Ticks);
        }

        [Fact]
        public void FaultingModule_IsDisabled_AndFrameReleasesAllInput()
        {
            var (mgr, s, p) = Setup(AssistLevel.Full);
            p.OnTick = (st, c) =>
            {
                c.Axis(InputChannel.MoveX, 1f, "about to fail");
                throw new InvalidOperationException("boom");
            };
            var f = mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.ModuleError));
            Assert.All(f.Outputs, o => Assert.False(o.Active)); // survival output released too
            Assert.True(mgr.IsFaulted("mining_assist"));
            Assert.Equal(1, mgr.Diagnostics.Modules["mining_assist"].Faults);
            Assert.Contains("boom", mgr.Diagnostics.Modules["mining_assist"].LastFault);

            // next frame: faulted module skipped, healthy one works again
            f = mgr.Tick(Snap.Ok(0.016, 1), new PlayerActivity());
            Assert.False(f.Inhibited);
            Assert.True(f.Outputs[(int)InputChannel.MoveY].Active);
            Assert.Equal(1, p.Ticks);

            mgr.ClearFault("mining_assist");
            mgr.Tick(Snap.Ok(0.032, 2), new PlayerActivity());
            Assert.Equal(2, p.Ticks);
        }

        [Fact]
        public void DuplicateIds_AreRejected()
        {
            var mgr = new ModuleManager(new AssistConfig());
            mgr.Register(new FakeModule("a", InputPriority.Physical));
            Assert.Throws<ArgumentException>(() => mgr.Register(new FakeModule("a", InputPriority.Survival)));
        }

        [Fact]
        public void Diagnostics_CountInterventionsAndOverrides()
        {
            var (mgr, s, _) = Setup(AssistLevel.Minimal);
            mgr.Tick(Snap.Ok(0), new PlayerActivity());
            var p = new PlayerActivity();
            p[InputChannel.MoveY] = true;
            mgr.Tick(Snap.Ok(0.016, 1), p);
            var st = mgr.Diagnostics.Modules["fall_assist"];
            Assert.Equal(1, st.InterventionFrames);
            Assert.Equal(1, st.PlayerOverrides);
            Assert.Equal(2, st.Ticks);
            Assert.Equal(2, mgr.Diagnostics.Frames);
        }
    }
}
