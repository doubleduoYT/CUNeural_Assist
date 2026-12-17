using CUNeural.Assist.Core.Math;

namespace CUNeural.Assist.Core.Physics
{
    public enum FallTier
    {
        /// <summary>F ≤ jumpSpeed: no damage at all.</summary>
        None = 0,
        /// <summary>Muscle damage only.</summary>
        Bruise = 1,
        /// <summary>Skin damage likely; bleeding above 2.6 J.</summary>
        Wound = 2,
        /// <summary>Dislocation likely.</summary>
        Dislocation = 3,
        /// <summary>Fracture likely.</summary>
        Fracture = 4,
    }

    public struct FallRisk
    {
        public float ImpactForce;
        /// <summary>Impact force in units of jumpSpeed.</summary>
        public float Ratio;
        public FallTier Tier;
        public float PSkin;
        public float PDislocation;
        public float PFracture;
        /// <summary>Probability of internal bleeding if the head/vital limbs take the hit.</summary>
        public float PInternalIfVital;
        /// <summary>0..1 scalar for prioritising (weighted sum of the above).</summary>
        public float Severity;
        public bool Known => MathUtil.IsFinite(Ratio);
    }

    /// <summary>
    /// Impact damage risk per limb hit, following the thresholds of the game's limb impact damage
    /// (docs/phase0-research.md 2.5). The game draws a uniform random threshold in [a·J, b·J],
    /// optionally scaled by muscle health, so the probability that force F exceeds it is
    /// clamp01((F/s − a) / (b − a)). Values are per limb and per contact; the real outcome also
    /// depends on armour, which this model ignores (conservative).
    /// </summary>
    public static class FallRiskModel
    {
        public static FallRisk Assess(float impactForce, float jumpSpeed, float muscleHealth = 100f)
        {
            var r = new FallRisk { ImpactForce = impactForce, Ratio = float.NaN };
            if (!(jumpSpeed > 0f) || !MathUtil.IsFinite(impactForce)) return r;
            float f = impactForce < 0f ? -impactForce : impactForce;
            float x = f / jumpSpeed;
            r.Ratio = x;
            if (x <= 1f)
            {
                r.Tier = FallTier.None;
                return r;
            }
            float m = MathUtil.Clamp(muscleHealth, 0f, 100f);
            float skinScale = m < 50f ? 0.632f : 1f;
            float boneScale = MathUtil.Clamp01(m * 0.01f + 0.5f);

            r.PSkin = Exceed(x, 1.55f * skinScale, 4.4f * skinScale);
            r.PDislocation = Exceed(x, 3.5f * boneScale, 5f * boneScale);
            r.PFracture = Exceed(x, 4f * boneScale, 7f * boneScale);
            r.PInternalIfVital = x > 2f ? 0.66f : 0f;

            if (r.PFracture >= 0.5f) r.Tier = FallTier.Fracture;
            else if (r.PDislocation >= 0.5f) r.Tier = FallTier.Dislocation;
            else if (r.PSkin >= 0.5f) r.Tier = FallTier.Wound;
            else r.Tier = FallTier.Bruise;

            float muscle = MathUtil.Clamp01((x - 1f) / 3f);
            r.Severity = MathUtil.Clamp01(0.15f * muscle + 0.2f * r.PSkin + 0.25f * r.PDislocation + 0.4f * r.PFracture);
            return r;
        }

        /// <summary>P(x &gt; U(a,b)) with a uniform threshold; a == b degenerates to a step.</summary>
        public static float Exceed(float x, float a, float b)
        {
            if (b <= a) return x > a ? 1f : 0f;
            return MathUtil.Clamp01((x - a) / (b - a));
        }

        /// <summary>
        /// Normal impact component: |v| · |cos(v, n)| for a contact normal <paramref name="normal"/>,
        /// i.e. the force the game uses for a limb hitting a surface.
        /// </summary>
        public static float NormalImpact(Vec2 relativeVelocity, Vec2 normal)
        {
            var n = normal.Normalized;
            float d = Vec2.Dot(relativeVelocity, n);
            return d < 0f ? -d : d;
        }
    }
}
