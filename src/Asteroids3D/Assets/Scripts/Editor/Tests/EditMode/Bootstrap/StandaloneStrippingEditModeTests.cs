using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace Tests.EditMode.Bootstrap
{
    [Category("Bootstrap")]
    public sealed class StandaloneStrippingEditModeTests
    {
        [Test]
        public void StandalonePlayer_UsesLowManagedStripping()
        {
            Assert.AreEqual(
                ManagedStrippingLevel.Low,
                PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone),
                "Standalone builds should strip unused engine and package code to cut assembly load time.");
        }
    }
}
