using Ships.Damage;

namespace Game.Player.Recorders
{
    /// <summary>
    /// Measures the player's shield regeneration over one open sector for its run-record row.
    /// It only samples: it subscribes to nothing and changes no combat state.
    /// </summary>
    public sealed class ShieldRecovery
    {
        public struct Tally
        {
            public float RegenSeconds;
            public int RegenStarts;
            public int ShieldRefills;
            public float ShieldRestored;
            public float ShieldDownSeconds;
            public float ContestedRegenSeconds;
            public float ContestedShieldRestored;
        }

        private Tally tally;
        private bool sampling;
        private bool haveSample;
        private bool lastRegenerating;
        private float lastShield;

        public void Open()
        {
            Reset();
            sampling = true;
        }

        public Tally Close()
        {
            sampling = false;
            return tally;
        }

        public void Reset()
        {
            sampling = false;
            haveSample = false;
            tally = default;
        }

        internal void Sample(bool regenerating, float shield, float maxShield, bool contested, float deltaTime)
        {
            if (!sampling) return;

            var was = haveSample && lastRegenerating;
            var previous = haveSample ? lastShield : shield;

            if (regenerating)
            {
                tally.RegenSeconds += deltaTime;
                if (contested)
                    tally.ContestedRegenSeconds += deltaTime;
            }

            if (regenerating && !was)
                tally.RegenStarts++;

            var gain = shield - previous;
            // IsRegenerating is already false on the sample that reaches full.
            if (gain > 0f && (regenerating || was))
            {
                tally.ShieldRestored += gain;
                if (contested)
                    tally.ContestedShieldRestored += gain;
            }

            if (was && previous < maxShield && shield >= maxShield)
                tally.ShieldRefills++;

            if (shield <= 0f)
                tally.ShieldDownSeconds += deltaTime;

            lastRegenerating = regenerating;
            lastShield = shield;
            haveSample = true;
        }

        public void Tick(RegenResource shield, bool contested, float deltaTime) =>
            Sample(shield.IsRegenerating, shield.CurrentValue, shield.MaxValue, contested, deltaTime);
    }
}
