using System;
using System.Linq;
using NUnit.Framework;
using UI.Audio;
using UI.Markers;
using UI.Objectives;
using UI.PlayerState;
using UI.Weapons;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.UI
{
    [Category("UI")]
    public class OverlayPrefabEditModeTests
    {
        private const string PrefabPath = "Assets/Prefabs/UI/UIOverlay.prefab";

        // The overlay skips a widget it cannot find, so a dropped one just goes missing in play.
        private static readonly Type[] Widgets =
        {
            typeof(UILockOnAudio), typeof(UIHealthAudio), typeof(UILaserAudio), typeof(UIBoostAudio),
            typeof(UIMissileWarningAudio), typeof(UIHudFeedbackAudio), typeof(BoostGaugeUI),
            typeof(WeaponReadoutBuilder), typeof(ObjectiveMarkers), typeof(ChargeTargetMarkers), typeof(ModRockRings),
        };

        [Test]
        public void EveryWidgetTheHudLooksUp_IsOnTheOverlayPrefab()
        {
            var overlay = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            Assert.That(Widgets.Where(widget => !overlay.GetComponentInChildren(widget, true)).Select(widget => widget.Name),
                Is.Empty);
        }
    }
}
