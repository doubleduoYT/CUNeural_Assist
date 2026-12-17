using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CUNeural.Runtime.Input;
using CUNeural.Runtime.Math;
using CUNeural.Runtime.Physics;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class ContractTests
    {
        private static IEnumerable<string[]> Rows(string name) =>
            File.ReadLines(Path.Combine(AppContext.BaseDirectory, name + ".csv")).Skip(1).Select(r => r.Split(','));

        [Fact]
        public void SharedFrames()
        {
            var rt = new ArbitrationRuntime();
            InputPriority priority = InputPriority.Physical;
            rt.Register(new FakeClient("assist") { OnTick = (s,a) =>
                a.Submit(Req.Axis("assist",priority,InputChannel.MoveX,1)) });
            rt.Register(new FakeClient("nav") { OnTick = (s,a) =>
                a.Submit(Req.Axis("nav",InputPriority.Navigation,InputChannel.MoveX,-1)) });
            foreach (var row in Rows("frames"))
            {
                var s = Snap.Ok(double.Parse(row[0],CultureInfo.InvariantCulture));
                var p = new PlayerActivity { [InputChannel.MoveX] = row[1] == "1" };
                s.Online = row[2] == "1";
                if (row[3] == "1") rt.EmergencyStop.Engage(s.UnscaledTime,"test");
                else rt.EmergencyStop.Clear();
                priority = (InputPriority)int.Parse(row[4]);
                Assert.Equal(row[5],rt.Step(s,p).Outputs[0].Owner ?? "none");
            }
        }

        [Fact]
        public void SharedPhysics()
        {
            var path = new List<TrajectorySample>();
            foreach (var row in Rows("physics"))
            {
                var v = row.Select(x => float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
                TrajectoryPredictor.PredictSteered(Vec2.Zero,new Vec2(v[0],v[1]),new Vec2(0,v[2]),
                    v[3],v[4],v[5],v[6],(int)v[7],v[8],v[8],path);
                Assert.Equal(v[9],path[1].Velocity.X,5);
                Assert.Equal(v[10],path[1].Velocity.Y,5);
            }
        }
    }
}
