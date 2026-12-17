using System;
using System.Collections.Generic;
using CUNeural.Assist.Core.Input;
using CUNeural.Assist.Core.Math;
using CUNeural.Assist.Core.Modules;
using CUNeural.Assist.Core.State;

namespace CUNeural.Assist.Core.Tests
{
    internal static class Snap
    {
        /// <summary>A valid, alive, standing, grounded single-player snapshot (mock).</summary>
        public static GameSnapshot Ok(double t = 0, long frame = 0) => new GameSnapshot
        {
            Source = DataSource.Mock,
            Valid = true,
            Alive = true,
            Conscious = true,
            Standing = true,
            Grounded = true,
            UnscaledTime = t,
            Frame = frame,
            JumpSpeed = 10f,
        };
    }

    /// <summary>Scriptable module for tests.</summary>
    internal sealed class FakeModule : AssistModule
    {
        private readonly string _id;
        private readonly InputPriority _prio;
        public Action<GameSnapshot, ModuleContext> OnTick = (s, c) => { };
        public int Suspensions;
        public int Ticks;
        public float LastStrength;

        public FakeModule(string id, InputPriority prio) { _id = id; _prio = prio; }
        public override string Id => _id;
        public override InputPriority Priority => _prio;

        public override void Tick(GameSnapshot state, ModuleContext ctx)
        {
            Ticks++;
            LastStrength = ctx.Strength;
            OnTick(state, ctx);
        }

        public override void OnSuspended() => Suspensions++;
    }

    internal static class Req
    {
        public static InputRequest Axis(string id, InputPriority p, InputChannel c, float v) =>
            new InputRequest(id, p, c, v, Vec2.Zero, "test");

        public static InputRequest Point(string id, InputPriority p, Vec2 pt) =>
            new InputRequest(id, p, InputChannel.Aim, 1f, pt, "test");
    }
}
