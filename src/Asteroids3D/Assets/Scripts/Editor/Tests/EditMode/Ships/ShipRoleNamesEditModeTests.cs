using NUnit.Framework;
using Ships;

namespace Tests.EditMode
{
    [Category("Ships")]
    public sealed class ShipRoleNamesEditModeTests
    {
        [TestCase("Assets/Visuals/Ships/Crimson/Crimson.fbx", "Crimson")]
        [TestCase("Assets/Visuals/Ships/Crimson/Other.fbx", null)]
        [TestCase("Assets/Visuals/Ships/Ship3/Study/Ship3.fbx", null)]
        [TestCase("Assets/Visuals/Studies/Crimson/Crimson.fbx", null)]
        [TestCase("Assets/Visuals/Ships/Crimson/Crimson.blend", null)]
        public void TryGetShipName_AcceptsOnlyTheMirroredHullPath(string path, string expected)
        {
            Assert.That(ShipRoleNames.TryGetShipName(path, out var name), Is.EqualTo(expected != null));
            Assert.That(name, Is.EqualTo(expected));
        }

        [TestCase("", "missing role node 'Hull'")]
        [TestCase("Hull,Wing", "unknown role node 'Wing'")]
        [TestCase("Hull,Hull", "duplicate role node 'Hull'")]
        public void Validate_ReportsMissingUnknownAndDuplicateRoles(string roles, string finding)
        {
            var nodes = roles.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            Assert.That(ShipRoleNames.Validate(nodes), Has.Count.EqualTo(1).And.Some.Contains(finding));
            Assert.That(ShipRoleNames.Validate(ShipRoleNames.Known), Is.Empty, "a full export is clean");
        }
    }
}
