namespace Combat.Tethers
{
    public readonly struct TetherSpec
    {
        public readonly float Stiffness;
        public readonly float Damping;
        public readonly float MaxForce;
        public readonly float ReelRate;
        public readonly float MinLength;
        public readonly float MaxStretch;
        public readonly float MaxSeconds;

        public TetherSpec(float stiffness, float damping, float maxForce, float reelRate, float minLength,
            float maxStretch, float maxSeconds)
        {
            Stiffness = stiffness;
            Damping = damping;
            MaxForce = maxForce;
            ReelRate = reelRate;
            MinLength = minLength;
            MaxStretch = maxStretch;
            MaxSeconds = maxSeconds;
        }
    }
}
