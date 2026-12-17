using CUNeural.Assist.Core.Config;
using CUNeural.Assist.Core.Modules;
using CUNeural.Runtime.Input;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class LiveTests
    {
        [Theory]
        [InlineData("manual")]
        [InlineData("online")]
        [InlineData("stop")]
        [InlineData("focus")]
        [InlineData("invalid")]
        public void SharedHostCancelsRoute(string reason)
        {
            var rt = new ArbitrationRuntime();
            using var mgr = new ModuleManager(new AssistConfig(), rt);
            bool cancelled = false;
            rt.Register(new NavigationClient(() => (1,0,true), () => cancelled = true));
            var s = Snap.Ok();
            var p = new PlayerActivity();
            Assert.True(mgr.Tick(s,p).Outputs[2].Pressed);
            if (reason == "manual") p[InputChannel.MoveY] = true;
            if (reason == "online") s.Online = true;
            if (reason == "stop") mgr.EmergencyStop.Engage(0,"test");
            if (reason == "focus") s.HasFocus = false;
            if (reason == "invalid") s.Valid = false;
            Assert.DoesNotContain(mgr.Tick(s,p).Outputs, o => o.Active);
            Assert.True(cancelled);
        }

        [Fact]
        public void SafetyCorrectionOwnsWholeMovementGroupInEitherRegistrationOrder()
        {
            foreach (bool navFirst in new[]{true,false})
            {
                var rt = new ArbitrationRuntime();
                var nav = new NavigationClient(() => (-1,0,true), () => {});
                if (navFirst) rt.Register(nav);
                using var mgr = new ModuleManager(new AssistConfig(),rt);
                if (!navFirst) rt.Register(nav);
                mgr.Register(new FakeModule("catch",InputPriority.Survival) {
                    OnTick = (s,c) => c.Axis(InputChannel.MoveY,1,"test") });
                var output = mgr.Tick(Snap.Ok(), null).Outputs;
                Assert.Equal("catch",output[1].Owner);
                Assert.False(output[0].Active);
                Assert.False(output[2].Active);
            }
        }
    }
}
