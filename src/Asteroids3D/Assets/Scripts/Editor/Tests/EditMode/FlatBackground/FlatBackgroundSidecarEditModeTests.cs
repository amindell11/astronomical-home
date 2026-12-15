using System;
using NUnit.Framework;
using Substrate.Services.Locales;

namespace Tests.EditMode.FlatBackground
{
    [Category("Sectors")]
    public sealed class FlatBackgroundSidecarEditModeTests
    {
        [Test]
        public void Parse_AcceptsItsOwnSchemaVersion_AndRejectsANewerOne()
        {
            static string Export(int version) => $"{{\"schema_version\": {version}, \"palette\": {{\"base\": [0, 0, 0], " +
                "\"primary\": [1, 0, 0], \"secondary\": [0, 1, 0], \"accent\": [0, 0, 1]}}";

            Assert.That(FlatBackgroundSidecar.Parse(Export(FlatBackgroundSidecar.SchemaVersion), "test").Primary.r, Is.EqualTo(1f));
            Assert.Throws<FormatException>(() => FlatBackgroundSidecar.Parse(Export(FlatBackgroundSidecar.SchemaVersion + 1), "test"));
        }
    }
}
