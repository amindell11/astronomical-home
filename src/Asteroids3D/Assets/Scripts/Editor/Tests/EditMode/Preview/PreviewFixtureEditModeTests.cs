using System;
using System.Collections.Generic;
using Game.Preview.Fixtures;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Tests.EditMode.Sectors;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Preview
{
    [TestFixture]
    [Category("Bootstrap")]
    public class PreviewFixtureEditModeTests
    {
        private readonly List<Object> trash = new();
        private Sector layout;
        private LocaleSky localeA;
        private LocaleSky localeB;
        private Faction faction;

        [SetUp]
        public void SetUp()
        {
            faction = Track(ScriptableObject.CreateInstance<Faction>());
            layout = ScratchDeals.BareLayout(trash, "VeinLayout");
            layout.SetIdentity(faction);
            localeA = Locale("LocaleA");
            localeB = Locale("LocaleB");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [TestCase(0)]
        [TestCase(2)]
        public void Resolve_StagesTheLayout_AtTheCallersPosition_UnderTheFixturesLocale(int landing)
        {
            var resolved = new PreviewFixture { layout = layout, locale = localeA }.Resolve(landing);

            Assert.AreSame(layout, resolved.Layout);
            Assert.AreSame(faction, resolved.Faction, "the faction is the layout's own");
            Assert.AreSame(localeA, resolved.Locale);
            Assert.AreEqual(landing, resolved.Position, "it lands where the caller's deal puts it");
        }

        [Test]
        public void TheFixturesLocale_ShowsAsIs()
        {
            var fixture = new PreviewFixture { layout = layout, locale = localeB };

            Assert.AreSame(localeB, fixture.Resolve(0).Locale);
        }

        [Test]
        public void AMissingLayout_Throws()
        {
            var fixture = new PreviewFixture { locale = localeA };
            var ex = Assert.Throws<InvalidOperationException>(() => fixture.Resolve(0));
            Assert.That(ex.Message, Does.Contain("no layout"));
        }

        [Test]
        public void AMissingLocale_ThrowsNamingTheLayout()
        {
            var fixture = new PreviewFixture { layout = layout };
            var ex = Assert.Throws<InvalidOperationException>(() => fixture.Resolve(0));
            Assert.That(ex.Message, Does.Contain("VeinLayout").And.Contain("locale"));
        }

        private LocaleSky Locale(string name)
        {
            var root = Track(new GameObject(name));
            root.SetActive(false);
            return root.AddComponent<LocaleSky>();
        }

        private T Track<T>(T item) where T : Object
        {
            trash.Add(item);
            return item;
        }
    }
}
