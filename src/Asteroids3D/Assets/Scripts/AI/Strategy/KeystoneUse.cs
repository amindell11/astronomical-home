namespace AI.Strategy
{
    /// <summary>How a decision uses the ship's keystone. The flight presses only once the kit's first-engage hold has passed.</summary>
    public enum KeystoneUse
    {
        Hold,
        // When the solver triggers a kit it models, or any other kit's sight fires on an engaged anchor.
        OnSight,
        Press,
    }
}
