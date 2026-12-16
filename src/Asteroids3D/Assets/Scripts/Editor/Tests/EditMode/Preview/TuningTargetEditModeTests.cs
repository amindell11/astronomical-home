using System;
using System.Linq;
using Game;
using Game.Preview;
using Game.Preview.Targets;
using NUnit.Framework;
using UnityEditor;

namespace Tests.EditMode.Preview
{
    [Category("Bootstrap")]
    public class TuningTargetEditModeTests
    {
        [Test]
        public void EveryTarget_OpensAPreview_AndTunesRealProfilesOnceEach()
        {
            var game = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            Assert.That(TuningTarget.All.Select(target => target.Name), Is.Unique, "the owner picks a target by name");
            foreach (var target in TuningTarget.All)
            {
                var profiles = target.Profiles(game).ToArray();

                Assert.That(target.Entries, Is.Not.Empty, $"{target.Name} opens a preview");
                Assert.That(profiles, Is.Not.Empty, $"{target.Name} tunes something");
                Assert.That(profiles.All(profile => profile), Is.True, $"{target.Name} lists a missing profile");
                Assert.That(profiles, Is.Unique, $"{target.Name} lists a profile twice");
            }
        }

        [Test]
        public void SwitchingTargets_KeepsAnOfferedEntry_ElseOpensAReplayBeforeAPlaytest()
        {
            foreach (var target in TuningTarget.All)
                foreach (PreviewEntry running in Enum.GetValues(typeof(PreviewEntry)))
                {
                    var entry = target.EntryAfterSwitch(running);

                    Assert.IsTrue(target.Offers(entry), $"{target.Name} never opens a preview it does not offer");
                    if (target.Offers(running)) Assert.AreEqual(running, entry, $"{target.Name} keeps the running preview");
                    else
                        Assert.AreEqual(target.Entries.All(PreviewHost.IsPlaytest), PreviewHost.IsPlaytest(entry),
                            $"{target.Name} opens a replay when it has one");
                }
        }

        [Test]
        public void EveryPreviewEntry_IsOfferedBySomeTarget()
        {
            foreach (PreviewEntry entry in Enum.GetValues(typeof(PreviewEntry)))
                Assert.IsTrue(TuningTarget.All.Any(target => target.Offers(entry)), $"{entry} has no tuning target");
        }
    }
}
