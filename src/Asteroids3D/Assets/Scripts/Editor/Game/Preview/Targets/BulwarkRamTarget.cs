using System;
using System.Collections.Generic;
using System.Linq;
using Cameras.Shake;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Keystones.Tells;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class BulwarkRamTarget : TuningTarget
    {
        public override string Name => "Bulwark ram";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.BulwarkRam };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game)
        {
            var kit = game.hangarOffer.ships.Select(ship => ship.KeystonePrefab as RamDash).Single(ram => ram);
            if (!game.ramImpactFeel || Linked<ScriptableObject>(kit, "impactFeel") != game.ramImpactFeel)
                throw new InvalidOperationException("Bulwark and the game host must reference the same ram impact profile.");
            return new ScriptableObject[]
            {
                game.ramImpactFeel,
                Linked<CameraShakeProfile>(kit.GetComponent<KeystoneShake>(), "profile"),
                Linked<KeystoneFlipbookFeel>(kit.GetComponent<KeystoneFlipbook>(), "feel")
            };
        }

        public override void DrawFields(SerializedObject profile)
        {
            if (profile.targetObject as CameraShakeProfile)
            {
                EditorGUILayout.PropertyField(profile.FindProperty("kick"), new GUIContent("Launch kick",
                    "Push along the launch heading as a fraction of the view half-height, from -0.2 to 0.2. The flight camera caps the total shake."));
                EditorGUILayout.PropertyField(profile.FindProperty("envelope"));
                return;
            }
            if (!(profile.targetObject as KeystoneFlipbookFeel))
            {
                base.DrawFields(profile);
                return;
            }
            var layers = profile.FindProperty("layers");
            for (var i = 0; i < layers.arraySize; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                if (layer.FindPropertyRelative("startsOn").enumValueIndex != (int)KeystoneFlipbookStart.Hit) continue;
                var name = layer.FindPropertyRelative("name").stringValue;
                EditorGUILayout.Slider(layer.FindPropertyRelative("size"), 0f, 4f, new GUIContent(name + " size",
                    "Multiplier on the drawn contact layer's width and length. Zero hides it and 4 quadruples its size."));
                EditorGUILayout.Slider(layer.FindPropertyRelative("opacity"), 0f, 1f, new GUIContent(name + " opacity",
                    "Contact layer opacity from 0, invisible, to 1, full authored brightness."));
            }
        }
    }
}
