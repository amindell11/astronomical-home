using Combat.Weapons.Conditions;

namespace UI.Hangar.Displays.Range.Ordnance
{
    internal readonly struct AmmoFill
    {
        public AmmoFill(int count, float progress)
        {
            Count = count;
            Progress = progress;
        }

        public int Count { get; }
        public float Progress { get; }
    }

    /// <summary>One ordnance rack on the glass: full, one round short from the launch, full again a reload later.</summary>
    internal static class SequentialAmmo
    {
        public static AmmoFill At(Rounds rounds, float launch, float time)
        {
            var progress = (time - launch) / rounds.ReloadTime;
            return time < launch || progress + 1e-6f >= 1f
                ? new AmmoFill(rounds.MaxAmmo, 0f)
                : new AmmoFill(rounds.MaxAmmo - 1, progress);
        }
    }
}
