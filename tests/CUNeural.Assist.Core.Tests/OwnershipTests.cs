using System;
using System.Collections.Generic;
using CUNeural.Optional;
using CUNeural.Runtime.Input;
using Xunit;

namespace CUNeural.Assist.Core.Tests
{
    public class OwnershipTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void LastOwnerReleases(bool playerFirst)
        {
            var writes = new List<bool>();
            using var keys = new OwnedKeys<int>(new ArbitrationRuntime(), (k,v) => writes.Add(v));
            keys.Set(1,"assist",false,true);
            keys.Set(1,"assist",false,true);
            keys.Set(1,"nav",false,true);
            keys.Set(1,"finger",true,true);
            keys.Set(1,"nav",false,false);
            if (playerFirst) keys.Set(1,"finger",true,false);
            else keys.Set(1,"assist",false,false);
            Assert.Equal(new[]{true}, writes);
            keys.Set(1,"finger",true,false);
            keys.Set(1,"assist",false,false);
            Assert.Equal(new[]{true,false}, writes);
        }

        [Fact]
        public void EmergencyRetainsManualInput()
        {
            var rt = new ArbitrationRuntime();
            var down = new Dictionary<int,bool>();
            using var keys = new OwnedKeys<int>(rt, (k,v) => down[k] = v);
            keys.Set(1,"a",false,true);
            keys.Set(1,"touch",true,true);
            keys.Set(2,"b",false,true);
            rt.EmergencyStop.Engage(0,"test");
            rt.Step(Snap.Ok(),null);
            Assert.True(down[1]);
            Assert.False(down[2]);
            keys.Set(1,"touch",true,false);
            Assert.False(down[1]);
        }

        [Fact]
        public void RetryEvenIfOneReleaseThrows()
        {
            var down = new Dictionary<int,bool>();
            bool fail = true;
            using var keys = new OwnedKeys<int>(new ArbitrationRuntime(), (k,v) => {
                if (k == 1 && !v && fail) throw new Exception();
                down[k] = v;
            });
            keys.Set(1,"a",false,true);
            keys.Set(2,"a",false,true);
            Assert.Throws<AggregateException>(keys.ReleaseAutomatic);
            Assert.False(down[2]);
            fail = false;
            keys.ReleaseAutomatic();
            Assert.False(down[1]);
        }
    }
}
