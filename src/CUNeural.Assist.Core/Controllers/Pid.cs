using CUNeural.Assist.Core.Math;

namespace CUNeural.Assist.Core.Controllers
{
    /// <summary>
    /// Scalar PID with derivative on measurement (no derivative kick on setpoint jumps),
    /// conditional-integration anti-windup and output clamping.
    /// </summary>
    public sealed class Pid
    {
        public float Kp, Ki, Kd;
        public float OutputMin = float.NegativeInfinity;
        public float OutputMax = float.PositiveInfinity;
        /// <summary>Absolute bound on the integral term's contribution.</summary>
        public float IntegralLimit = float.PositiveInfinity;

        private float _integral;
        private float _lastMeasurement;
        private bool _hasLast;

        public Pid(float kp, float ki, float kd)
        {
            Kp = kp; Ki = ki; Kd = kd;
        }

        public float Integral => _integral;

        public void Reset()
        {
            _integral = 0f;
            _hasLast = false;
        }

        public float Update(float setpoint, float measurement, float dt)
        {
            if (!(dt > 0f) || !MathUtil.IsFinite(setpoint) || !MathUtil.IsFinite(measurement))
                return 0f;
            float error = setpoint - measurement;
            float d = _hasLast ? -(measurement - _lastMeasurement) / dt : 0f;
            _lastMeasurement = measurement;
            _hasLast = true;

            float p = Kp * error;
            float candidate = _integral + Ki * error * dt;
            candidate = MathUtil.Clamp(candidate, -IntegralLimit, IntegralLimit);
            float unclamped = p + candidate + Kd * d;
            float output = MathUtil.Clamp(unclamped, OutputMin, OutputMax);
            // anti-windup: only integrate if not saturated, or if integrating drives back from saturation
            bool saturatedHigh = unclamped > OutputMax && error > 0f;
            bool saturatedLow = unclamped < OutputMin && error < 0f;
            if (!saturatedHigh && !saturatedLow) _integral = candidate;
            return output;
        }
    }
}
