using System;
using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Modules;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Safety;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    /// <summary>
    /// Regression tests for the shared runtime: simultaneous owners, emergency stop, manual override,
    /// module conflicts, online detection and the Assist locomotion guard. All mock data.
    /// </summary>
    public class RuntimeRegressionTests
    {
        [Fact]
        public void UnloadReleasesClientAndAllowsReload()
        {
            var runtime = new ArbitrationRuntime();
            var manager = new ModuleManager(new AssistConfig(), runtime);
            manager.Dispose();
            Assert.Empty(runtime.Clients);
            using var next = new ModuleManager(new AssistConfig(), runtime);
            Assert.Single(runtime.Clients);
        }

        private static (ArbitrationRuntime rt, ModuleManager mgr, FakeClient nav) TwoClients(AssistLevel level = AssistLevel.Smart)
        {
            var rt = new ArbitrationRuntime();
            var mgr = new ModuleManager(new AssistConfig { Level = level }, rt);
            var nav = new FakeClient("cuneural_navigator");
            rt.Register(nav);
            return (rt, mgr, nav);
        }

        [Fact]
        public void SimultaneousOwners_SurvivalBeatsNavigation_NavigationBeatsEfficiency()
        {
            var (rt, mgr, nav) = TwoClients();
            var fall = new FakeModule("fall_assist", InputPriority.Survival);
            var eff = new FakeModule("energy_assist", InputPriority.Efficiency);
            fall.OnTick = (s, c) => c.Axis(InputChannel.MoveY, 1f, "grab");
            eff.OnTick = (s, c) => c.Axis(InputChannel.MoveX, 0.5f, "efficiency");
            mgr.Register(fall);
            mgr.Register(eff);
            nav.OnTick = (s, a) =>
            {
                a.Submit(Req.Axis("navigator", InputPriority.Navigation, InputChannel.MoveX, -1f));
                a.Submit(Req.Axis("navigator", InputPriority.Navigation, InputChannel.MoveY, -1f));
            };
            var f = rt.Step(Snap.Ok(), new PlayerActivity());
            Assert.Equal("fall_assist", f.Outputs[(int)InputChannel.MoveY].Owner);
            Assert.Equal(1f, f.Outputs[(int)InputChannel.MoveY].Value);
            Assert.Equal("navigator", f.Outputs[(int)InputChannel.MoveX].Owner);
            Assert.Equal(-1f, f.Outputs[(int)InputChannel.MoveX].Value);
        }

        [Fact]
        public void SimultaneousOwners_EachChannelHasExactlyOneOwner()
        {
            var (rt, mgr, nav) = TwoClients();
            var a = new FakeModule("a", InputPriority.Physical);
            var b = new FakeModule("b", InputPriority.Physical);
            a.OnTick = (s, c) => c.Axis(InputChannel.MoveX, 1f, "a");
            b.OnTick = (s, c) => c.Axis(InputChannel.MoveX, -1f, "b");
            mgr.Register(a);
            mgr.Register(b);
            nav.OnTick = (s, ar) => ar.Submit(Req.Axis("navigator", InputPriority.Navigation, InputChannel.MoveX, 0.3f));
            var f = rt.Step(Snap.Ok(), new PlayerActivity());
            // equal priority conflict: first registered wins, never a blend
            Assert.Equal("a", f.Outputs[(int)InputChannel.MoveX].Owner);
            Assert.Equal(1f, f.Outputs[(int)InputChannel.MoveX].Value);
        }

        [Fact]
        public void ModuleConflict_LoserIsReportedAsDropped()
        {
            var (rt, mgr, _) = TwoClients();
            var hi = new FakeModule("hi", InputPriority.Interaction);
            var lo = new FakeModule("lo", InputPriority.Physical);
            hi.OnTick = (s, c) => c.Pointer(new CUNeural.Runtime.Math.Vec2(1, 1), "hi");
            lo.OnTick = (s, c) => c.Pointer(new CUNeural.Runtime.Math.Vec2(9, 9), "lo");
            mgr.Register(lo);
            mgr.Register(hi);
            string dropped = null;
            rt.Arbiter.RequestDropped += (r, why) => { if (why == "lower priority") dropped = r.ModuleId; };
            var f = rt.Step(Snap.Ok(), new PlayerActivity());
            Assert.Equal("hi", f.Outputs[(int)InputChannel.Aim].Owner);
            Assert.Equal("lo", dropped);
        }

        [Fact]
        public void EmergencyStop_IsShared_AndStopsEveryClient()
        {
            var (rt, mgr, nav) = TwoClients();
            var m = new FakeModule("m", InputPriority.Survival);
            m.OnTick = (s, c) => c.Axis(InputChannel.MoveY, 1f, "x");
            mgr.Register(m);
            nav.OnTick = (s, a) => a.Submit(Req.Axis("navigator", InputPriority.Navigation, InputChannel.MoveX, 1f));
            rt.Step(Snap.Ok(0), new PlayerActivity());
            Assert.Same(rt.EmergencyStop, mgr.EmergencyStop);

            mgr.EmergencyStop.Engage(0.1, "hotkey");
            var f = rt.Step(Snap.Ok(0.1), new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.EmergencyStop));
            foreach (var o in f.Outputs) Assert.False(o.Active);
            Assert.Equal(1, nav.Suspensions);
            Assert.Equal(1, m.Suspensions);
            int navTicks = nav.Ticks;
            for (int i = 0; i < 10; i++) rt.Step(Snap.Ok(1 + i), new PlayerActivity());
            Assert.Equal(navTicks, nav.Ticks); // latched
        }

        [Fact]
        public void ManualOverride_PlayerTakesChannel_FromEveryClient_ForLockout()
        {
            var (rt, mgr, nav) = TwoClients();
            mgr.Config.PlayerOverrideLockoutSeconds = 0.5f;
            var m = new FakeModule("m", InputPriority.Survival);
            m.OnTick = (s, c) => c.Axis(InputChannel.MoveX, 1f, "x");
            mgr.Register(m);
            nav.OnTick = (s, a) => a.Submit(Req.Axis("navigator", InputPriority.Navigation, InputChannel.MoveX, 1f));
            Assert.True(mgr.Tick(Snap.Ok(0), new PlayerActivity()).Outputs[0].Active);

            var p = new PlayerActivity();
            p[InputChannel.MoveX] = true;
            var f = mgr.Tick(Snap.Ok(0.1), p);
            Assert.False(f.Outputs[(int)InputChannel.MoveX].Active);
            Assert.Equal(1, mgr.Diagnostics.For("m").PlayerOverrides);
            Assert.False(mgr.Tick(Snap.Ok(0.5), new PlayerActivity()).Outputs[0].Active);
            Assert.True(mgr.Tick(Snap.Ok(0.7), new PlayerActivity()).Outputs[0].Active);
        }

        [Fact]
        public void GlobalTouch_OnMobile_ReleasesAllChannels()
        {
            var (rt, mgr, _) = TwoClients();
            var m = new FakeModule("m", InputPriority.Interaction);
            m.OnTick = (s, c) => { c.Pointer(new CUNeural.Runtime.Math.Vec2(1, 2), "x"); c.Button(InputChannel.Use, true, "x"); };
            mgr.Register(m);
            var f = mgr.Tick(Snap.Ok(0), new PlayerActivity { Global = true });
            foreach (var o in f.Outputs) Assert.False(o.Active);
        }

        [Fact]
        public void OnlineSession_InhibitsAllClients()
        {
            var (rt, mgr, nav) = TwoClients();
            var m = new FakeModule("m", InputPriority.Survival);
            m.OnTick = (s, c) => c.Axis(InputChannel.MoveY, 1f, "x");
            mgr.Register(m);
            var s0 = Snap.Ok(0);
            s0.Online = true;
            var f = rt.Step(s0, new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.Online));
            Assert.Equal(0, m.Ticks);
            Assert.Equal(0, nav.Ticks);
            foreach (var o in f.Outputs) Assert.False(o.Active);
        }

        [Fact]
        public void AssistDisabled_DoesNotStopOtherClients()
        {
            var (rt, mgr, nav) = TwoClients(AssistLevel.Off);
            nav.OnTick = (s, a) => a.Submit(Req.Axis("navigator", InputPriority.Navigation, InputChannel.MoveX, 1f));
            var f = mgr.Tick(Snap.Ok(), new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.LevelOff));
            Assert.Equal(InhibitReason.None, f.GlobalInhibit);
            Assert.True(f.Outputs[(int)InputChannel.MoveX].Active);
        }

        [Fact]
        public void ClientException_ReleasesAllInput_AndFaultsOnlyThatClient()
        {
            var (rt, mgr, nav) = TwoClients();
            var m = new FakeModule("m", InputPriority.Survival);
            m.OnTick = (s, c) => c.Axis(InputChannel.MoveY, 1f, "x");
            mgr.Register(m);
            nav.Throw = true;
            var f = rt.Step(Snap.Ok(0), new PlayerActivity());
            Assert.True(f.Inhibit.HasFlag(InhibitReason.ModuleError));
            foreach (var o in f.Outputs) Assert.False(o.Active);
            Assert.True(rt.IsFaulted(nav));
            f = rt.Step(Snap.Ok(1), new PlayerActivity());
            Assert.Equal(InhibitReason.None, f.Inhibit);
            Assert.True(f.Outputs[(int)InputChannel.MoveY].Active);
        }

        [Fact]
        public void AssistModules_CannotUseNavigationPriority()
        {
            var mgr = new ModuleManager(new AssistConfig());
            Assert.Throws<ArgumentException>(() => mgr.Register(new FakeModule("walker", InputPriority.Navigation)));
        }

        [Fact]
        public void DuplicateClientIds_AreRejected()
        {
            var rt = new ArbitrationRuntime();
            rt.Register(new FakeClient("x"));
            Assert.Throws<ArgumentException>(() => rt.Register(new FakeClient("x")));
        }

        [Fact]
        public void LocomotionGuard_RefusesSustainedMovement_ThenCoolsDown()
        {
            var mgr = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            var walker = new FakeModule("sneaky_walker", InputPriority.Physical);
            bool hold = true;
            walker.OnTick = (s, c) => { if (hold) c.Axis(InputChannel.MoveX, 1f, "walk"); };
            mgr.Register(walker);
            double t = 0;
            int activeFrames = 0;
            for (int i = 0; i < 300; i++, t += 1.0 / 60)
                if (mgr.Tick(Snap.Ok(t, i), new PlayerActivity()).Outputs[0].Active) activeFrames++;
            // at most ~2 s of the 5 s are allowed
            Assert.InRange(activeFrames, 110, 122);
            Assert.True(mgr.Guard.Refusals > 0);

            // continuing to push keeps it blocked; stopping for 1 s re-arms it
            hold = false;
            for (int i = 0; i < 70; i++, t += 1.0 / 60) mgr.Tick(Snap.Ok(t), new PlayerActivity());
            hold = true;
            Assert.True(mgr.Tick(Snap.Ok(t), new PlayerActivity()).Outputs[0].Active);
        }

        [Fact]
        public void LocomotionGuard_AllowsShortCorrectivePulses()
        {
            var mgr = new ModuleManager(new AssistConfig { Level = AssistLevel.Full });
            var m = new FakeModule("pulse", InputPriority.Physical);
            int frame = 0;
            m.OnTick = (s, c) => { if (frame % 60 < 30) c.Axis(InputChannel.MoveX, -1f, "counter"); };
            mgr.Register(m);
            for (frame = 0; frame < 600; frame++)
            {
                var f = mgr.Tick(Snap.Ok(frame / 60.0), new PlayerActivity());
                Assert.Equal(frame % 60 < 30, f.Outputs[0].Active);
            }
            Assert.Equal(0, mgr.Guard.Refusals);
        }

        [Fact]
        public void LocomotionGuard_DoesNotLimitPointerOrUse()
        {
            var g = new LocomotionGuard();
            for (int i = 0; i < 1000; i++)
            {
                Assert.True(g.Allow("m", InputChannel.Aim, 1f, i * 0.016));
                Assert.True(g.Allow("m", InputChannel.Use, 1f, i * 0.016));
            }
        }

        [Fact]
        public void StopDuringClientTickDiscardsEarlierRequests()
        {
            var rt = new ArbitrationRuntime();
            rt.Register(new FakeClient("nav") { OnTick = (s,a) =>
                a.Submit(Req.Axis("nav",InputPriority.Navigation,InputChannel.MoveX,1)) });
            rt.Register(new FakeClient("stop") { OnTick = (s,a) => rt.EmergencyStop.Engage(0,"test") });
            var frame = rt.Step(Snap.Ok(),null);
            Assert.True(frame.Inhibited);
            Assert.DoesNotContain(frame.Outputs,o => o.Active);
        }

        [Fact]
        public void DiagnosticsLogTransitionsWithoutPointerCoordinates()
        {
            var path = System.IO.Path.GetTempFileName();
            try
            {
                using (var mgr = new ModuleManager(new AssistConfig { DiagnosticsCsv = true }))
                {
                    mgr.Diagnostics.OpenCsv(path, "sim");
                    var m = new FakeModule("probe",InputPriority.Survival);
                    m.OnTick = (s,c) => c.Pointer(new Runtime.Math.Vec2(1234,1234),"private");
                    mgr.Register(m);
                    mgr.Tick(Snap.Ok(),null);
                    mgr.Tick(Snap.Ok(0.1),null);
                    mgr.EmergencyStop.Engage(0.2,"test");
                    mgr.Tick(Snap.Ok(0.2),null);
                }
                string log = System.IO.File.ReadAllText(path);
                Assert.Contains("acquire,probe,Aim",log);
                Assert.Contains("release,probe,Aim",log);
                Assert.Contains("EmergencyStop",log);
                Assert.DoesNotContain("private",log);
                Assert.DoesNotContain("1234",log);
            }
            finally { System.IO.File.Delete(path); }
        }

        [Theory]
        [InlineData(InputChannel.MoveX)]
        [InlineData(InputChannel.MoveY)]
        [InlineData(InputChannel.Jump)]
        public void GuardBoundariesSurviveSuspension(InputChannel c)
        {
            var g = new LocomotionGuard();
            for (int i = 0; i <= 16; ++i) Assert.True(g.Allow("test",c,1,i / 8.0));
            Assert.False(g.Allow("test",c,1,2.125));
            g.Reset("test");
            Assert.False(g.Allow("test",c,1,3));
            Assert.True(g.Allow("test",c,1,4));
        }
    }
}
