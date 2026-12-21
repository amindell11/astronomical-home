namespace Ships.Presentation
{
    /// <summary>A part of a ship's visual rig; the rig hands it the ship's <see cref="ShipView"/> once, when it attaches.</summary>
    public interface IShipVisual
    {
        void Bind(in ShipView view);
    }
}
