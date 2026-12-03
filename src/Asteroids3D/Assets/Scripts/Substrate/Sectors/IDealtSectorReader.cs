using Substrate.Sessions;

namespace Substrate.Sectors
{
    /// <summary>
    /// A sector part that reads values from its dealt sector at setup. Every dealt sector is checked
    /// against its layout's readers when it is made, so one missing a value fails before any load.
    /// </summary>
    public interface IDealtSectorReader
    {
        /// <summary>Throws, naming the value, when <paramref name="dealt"/> lacks one this part reads.</summary>
        void CheckDealt(DealtSector dealt);
    }
}
