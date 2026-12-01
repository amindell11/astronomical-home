using Game.Tutorial;
using NUnit.Framework;
using Substrate.Sectors.Elements.Stations;

namespace Tests.EditMode.Tutorial
{
    [Category("UI")]
    public class FirstSectorTutorialEditModeTests
    {
        [Test]
        public void StationsText_NamesOnlyTheKindsTheSectorHas()
        {
            var text = FirstSectorTutorial.StationsText(new[] { StationKind.Mod, StationKind.Repair });
            StringAssert.Contains("MOD   Install an upgrade\nREPAIR   Patch your hull", text);
            StringAssert.DoesNotContain("ARMORY", text);
        }

        [Test]
        public void StationsText_ListsEachKindOnItsOwnLine()
        {
            var text = FirstSectorTutorial.StationsText(new[] { StationKind.Repair, StationKind.Mod, StationKind.Armory });
            StringAssert.Contains("REPAIR   Patch your hull\nMOD   Install an upgrade\nARMORY   Change a weapon", text);
        }

        [Test]
        public void StationsText_OneKind_StandsAlone()
        {
            var text = FirstSectorTutorial.StationsText(new[] { StationKind.Armory });
            StringAssert.Contains("BEFORE THE ALARM\nARMORY   Change a weapon", text);
        }
    }
}
