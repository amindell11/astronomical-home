using NUnit.Framework;
using Tests.PlayMode.Common;

namespace Tests.PlayMode
{
    /// <summary>Applies <see cref="LockedPacingAttribute"/> to every test in this namespace and below.</summary>
    [SetUpFixture, LockedPacing]
    public sealed class PlayModePacing
    {
    }
}
