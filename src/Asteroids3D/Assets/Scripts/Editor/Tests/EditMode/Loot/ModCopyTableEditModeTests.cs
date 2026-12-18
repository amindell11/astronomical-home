using System;
using System.Linq;
using Loot;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Loot
{
    [Category("Ships")]
    public sealed class ModCopyTableEditModeTests
    {
        private const string Header = "Asset,Kind,DisplayName,Effect";
        private const string CopyPath = "Assets/Settings/Loot/ModCopy.csv";
        private const string PoolPath = "Assets/Settings/Weapons/Mods/LullMods.asset";

        [TestCase("", "header row")]
        [TestCase("Kind,DisplayName,Effect", "Asset")]
        [TestCase("Asset,Kind,Effect", "DisplayName")]
        [TestCase("Asset,Kind,DisplayName", "Effect")]
        [TestCase(Header + "\n\"unterminated", "unclosed quote")]
        [TestCase(Header + "\nOrbit,Keystone mod,Orbit", "row 1")]
        [TestCase(Header + "\n,Keystone mod,Orbit,Circles", "row 1")]
        [TestCase(Header + "\nOrbit,Keystone mod,,Circles", "Orbit")]
        [TestCase(Header + "\nDup,Ship passive,One,a\nDup,Ship passive,Two,b", "Dup")]
        public void Parse_ABrokenFile_FailsByNamingWhatToFix(string csv, string named)
        {
            var error = Assert.Throws<FormatException>(() => ModCopyTable.Parse(csv));
            Assert.That(error.Message, Does.Contain(named));
        }

        [Test]
        public void EveryLullMod_ReadsItsOwnCompleteRow()
        {
            var table = ModCopyTable.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(CopyPath).text);
            var mods = AssetDatabase.FindAssets("t:LullMod")
                .Select(guid => AssetDatabase.LoadAssetAtPath<LullMod>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
            Assert.That(AssetDatabase.LoadAssetAtPath<LullModPool>(PoolPath).mods, Is.SubsetOf(mods),
                "test premise: the search reaches the lull pool");

            CollectionAssert.AreEquivalent(mods.Select(mod => mod.name), table.Assets,
                "one row per lull mod asset, and no row without one");

            foreach (var mod in mods)
            {
                var copy = table.Find(mod.name);
                Assert.AreEqual(copy.DisplayName, mod.DisplayName, $"{mod.name} reads the shipped file");
                if (mod as BehaviourMod != null)
                    Assert.That(copy.Effect, Is.Not.Empty.And.EqualTo(mod.Effect), $"{mod.name} needs an Effect");
                else
                    Assert.IsEmpty(copy.Effect, $"{mod.name} writes its effect from its numbers; leave Effect blank");
            }
        }
    }
}
