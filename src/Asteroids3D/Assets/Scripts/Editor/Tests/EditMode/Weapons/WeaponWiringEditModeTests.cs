using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Movement;
using NUnit.Framework;
using Ships.Loadout;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    /// <summary>One rule each over every weapon and shot prefab we ship, so a new weapon is checked the day it lands.</summary>
    [TestFixture]
    [Category("Weapons")]
    public class WeaponWiringEditModeTests
    {
        private const string PrefabFolder = "Assets/Prefabs/Weapons";
        private const string OfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";

        // The mount fills the fire point; the others fall back when empty.
        private static readonly string[] MayBeEmpty = { "firePoint", "aimSettingsOverride", "lineMaterial", "burstPrefab" };

        private static IEnumerable<GameObject> Prefabs() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)));

        private static WeaponComponent[] Weapons()
        {
            var weapons = Prefabs().Select(prefab => prefab.GetComponent<WeaponComponent>()).Where(weapon => weapon).ToArray();
            Assert.IsNotEmpty(weapons, $"test premise: weapons ship under {PrefabFolder}");
            return weapons;
        }

        private static ItemSubset Offer() => AssetDatabase.LoadAssetAtPath<ItemSubset>(OfferPath);

        [Test]
        public void EveryWeaponAndShot_HasEveryReferenceSet()
        {
            var empty = new List<string>();
            foreach (var prefab in Prefabs())
            foreach (var part in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!part)
                {
                    empty.Add($"{prefab.name}: a component's script is missing");
                    continue;
                }
                if (part.GetType().Assembly != typeof(WeaponComponent).Assembly) continue;

                using var serialized = new SerializedObject(part);
                var property = serialized.GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference
                        && !MayBeEmpty.Contains(property.name) && !IsSet(property))
                        empty.Add($"{prefab.name}: {part.GetType().Name}.{property.propertyPath}");
            }

            Assert.IsEmpty(empty, "Unassigned references:\n  " + string.Join("\n  ", empty));
        }

        [Test]
        public void EveryShotMaterial_HasItsPaintedMaps()
        {
            var materials = Prefabs()
                .SelectMany(prefab => prefab.GetComponentsInChildren<Renderer>(true))
                .SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material && AssetDatabase.GetAssetPath(material.shader).StartsWith("Assets/"))
                .Distinct();
            foreach (var material in materials)
            {
                using var serialized = new SerializedObject(material);
                var slots = serialized.FindProperty("m_SavedProperties.m_TexEnvs");
                for (var i = 0; i < slots.arraySize; i++)
                {
                    var slot = slots.GetArrayElementAtIndex(i);
                    var map = slot.FindPropertyRelative("first").stringValue;
                    // Glow and the paint layers are optional; every other map is what the shot is drawn with.
                    if (!map.EndsWith("Map") || map == "_GlowMap" || map.StartsWith("_Paint") || !material.HasProperty(map)) continue;
                    Assert.NotZero(slot.FindPropertyRelative("second.m_Texture").objectReferenceInstanceIDValue, $"{material.name} has no {map}");
                }
            }
        }

        [Test]
        public void AiPilots_OpenFireWithinReach_AndHoldWhereTheyCanFire()
        {
            foreach (var weapon in Weapons())
            {
                Assert.That(weapon.FireRange, Is.LessThanOrEqualTo(Reach(weapon)),
                    $"{weapon.name}: AI opens fire past the distance its shots fly");

                if (weapon.HoldRange is not { } hold) continue;
                var clearShot = new TargetingContext { distanceToTarget = hold, hasLineOfSight = true };
                Assert.IsTrue(weapon.InEnvelope(in clearShot),
                    $"{weapon.name}: AI holds {hold} m away, where it never fires");
            }
        }

        [Test]
        public void EveryWeaponWhoseShotFliesStraight_AimsAheadOfAMovingTarget()
        {
            var shooter = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            foreach (var weapon in Weapons().Where(weapon => Shot(weapon) as Laser || Shot(weapon) as Harpoon))
                Assert.Greater(weapon.AimPoint(in shooter, new Vector2(0f, 10f), Vector2.right).x, 0f,
                    $"{weapon.name}: AI shoots behind a ship that crosses its nose");
        }

        [Test]
        public void OnlyTheOfferedRippers_ScatterTheirSlugs()
        {
            foreach (var rippers in Weapons().OfType<Rippers>().Except(Offer().weapons.OfType<Rippers>()))
                Assert.Zero(rippers.SpreadDegrees, $"{rippers.name}: enemy aim error is the pilot's, not the gun's");
        }

        [Test]
        public void AHitThatSkipsShields_NeverKillsAFullHull()
        {
            var offer = Offer();
            Assert.IsNotEmpty(offer.ships, OfferPath);
            foreach (var weapon in offer.weapons)
            {
                // A missile's direct hit is the one shot that skips shields.
                var missile = Shot(weapon) as Missile;
                if (!missile) continue;
                foreach (var ship in offer.ships)
                    Assert.That(missile.Damage, Is.LessThan(ship.ResolveStats().maxHealth),
                        $"one {weapon.name} hit kills a full {ship.name} through its shield");
            }
        }

        private static float Reach(WeaponComponent weapon)
        {
            var railgun = weapon as Railguns;
            if (railgun) return railgun.BeamRange;
            var shot = Shot(weapon);
            var missile = shot as Missile;
            return missile ? missile.Reach : shot.MaxDistance;
        }

        private static ProjectileBase Shot(WeaponComponent weapon)
        {
            using var serialized = new SerializedObject(weapon);
            return serialized.FindProperty(nameof(WeaponBase<ProjectileBase>.projectilePrefab))?.objectReferenceValue as ProjectileBase;
        }

        // The hosted suite imports no PNGs, so a set icon loads as missing there.
        private static bool IsSet(SerializedProperty reference) =>
            reference.objectReferenceValue
            || reference.type.Contains(nameof(Sprite)) && reference.objectReferenceInstanceIDValue != 0;
    }
}
