using System;
using System.Collections.Generic;
using CUNeural.Runtime.Math;

namespace CUNeural.Runtime.Physics
{
    public struct TrajectorySample
    {
        public float Time;
        public Vec2 Position;
        public Vec2 Velocity;
    }

    /// <summary>
    /// Ballistic prediction of the body's centre, integrated the way Unity's 2D solver steps a free
    /// rigidbody (semi-implicit Euler, linear drag applied as v *= 1 / (1 + drag·dt)).
    /// It ignores contacts, air-control forces and the game's jump gravity boost, so it is only
    /// valid for an unsupported, non-climbing body. Callers must treat it as a prediction.
    /// </summary>
    public static class TrajectoryPredictor
    {
        public static void Predict(Vec2 position, Vec2 velocity, Vec2 gravity, float linearDrag,
                                   float fixedDt, float horizon, List<TrajectorySample> output, Vec2 extraAcceleration = default)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (!(fixedDt > 0f)) throw new ArgumentOutOfRangeException(nameof(fixedDt));
            output.Clear();
            int steps = (int)System.Math.Ceiling(horizon / fixedDt);
            if (steps > 4096) steps = 4096;
            var p = position;
            var v = velocity;
            float dragFactor = linearDrag > 0f ? 1f / (1f + linearDrag * fixedDt) : 1f;
            output.Add(new TrajectorySample { Time = 0f, Position = p, Velocity = v });
            for (int i = 1; i <= steps; i++)
            {
                v = (v + (gravity + extraAcceleration) * fixedDt) * dragFactor;
                p = p + v * fixedDt;
                output.Add(new TrajectorySample { Time = i * fixedDt, Position = p, Velocity = v });
            }
        }

        /// <summary>
        /// Prediction with the game's air control: while standing, Body.FixedUpdate adds
        /// <paramref name="steerForce"/>·sign each physics step only while the horizontal speed in the held
        /// direction is below <paramref name="maxSpeed"/>. <paramref name="steer"/> is -1, 0 or +1.
        /// </summary>
        public static void PredictSteered(Vec2 position, Vec2 velocity, Vec2 gravity, float linearDrag, float mass,
                                          float steerForce, float maxSpeed, int steer,
                                          float fixedDt, float horizon, List<TrajectorySample> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (!(fixedDt > 0f)) throw new ArgumentOutOfRangeException(nameof(fixedDt));
            output.Clear();
            int steps = (int)System.Math.Ceiling(horizon / fixedDt);
            if (steps > 4096) steps = 4096;
            float ax = (steer != 0 && mass > 0f && MathUtil.IsFinite(steerForce)) ? steerForce / mass : 0f;
            bool capped = MathUtil.IsFinite(maxSpeed);
            var p = position;
            var v = velocity;
            float dragFactor = linearDrag > 0f ? 1f / (1f + linearDrag * fixedDt) : 1f;
            output.Add(new TrajectorySample { Time = 0f, Position = p, Velocity = v });
            for (int i = 1; i <= steps; i++)
            {
                var a = gravity;
                if (steer > 0 && (!capped || v.X < maxSpeed)) a = a + new Vec2(ax, 0f);
                if (steer < 0 && (!capped || v.X > -maxSpeed)) a = a - new Vec2(ax, 0f);
                v = (v + a * fixedDt) * dragFactor;
                p = p + v * fixedDt;
                output.Add(new TrajectorySample { Time = i * fixedDt, Position = p, Velocity = v });
            }
        }

        /// <summary>
        /// Closed-form drag-free time to fall a height <paramref name="drop"/> (&gt;0) starting with vertical
        /// velocity <paramref name="vy"/> under gravity magnitude <paramref name="g"/>.
        /// Returns NaN if the inputs are invalid.
        /// </summary>
        public static float TimeToDrop(float drop, float vy, float g)
        {
            if (!(g > 0f) || !(drop >= 0f)) return float.NaN;
            // y(t) = vy t - g t²/2 = -drop  →  g t²/2 - vy t - drop = 0
            double disc = (double)vy * vy + 2.0 * g * drop;
            return (float)((vy + System.Math.Sqrt(disc)) / g);
        }

        /// <summary>Drag-free downward speed (positive) after falling <paramref name="drop"/>.</summary>
        public static float ImpactSpeed(float drop, float vy, float g)
        {
            if (!(g > 0f) || !(drop >= 0f)) return float.NaN;
            return (float)System.Math.Sqrt((double)vy * vy + 2.0 * g * drop);
        }
    }
}
