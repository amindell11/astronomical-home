using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Fixtures
{
    [CustomPropertyDrawer(typeof(PreviewFixture))]
    internal sealed class PreviewFixtureDrawer : PropertyDrawer
    {
        private const float ToggleWidth = 16f;
        private const string OwnTooltip = "Ticked: the fixture flies its own value, edited on this line. " +
                                          "Unticked: it flies its pacing asset's value.";

        private static readonly (PreviewFixtureOwn flag, string label, string[] names)[] Fields =
        {
            (PreviewFixtureOwn.Elite, "Elite", new[] { nameof(PacingBlock.elite) }),
            (PreviewFixtureOwn.Waves, "Waves", new[] { nameof(PacingBlock.phases) }),
            (PreviewFixtureOwn.WaveCap, "Caps", new[] { nameof(PacingBlock.rivalCap), nameof(PacingBlock.minionCap) }),
            (PreviewFixtureOwn.Patrols, "Patrols", new[] { nameof(PacingBlock.patrols) }),
            (PreviewFixtureOwn.SearchSeconds, "Search", new[] { nameof(PacingBlock.searchSeconds) }),
            (PreviewFixtureOwn.RepairStations, "Repairs", new[] { nameof(PacingBlock.repairStations) }),
            (PreviewFixtureOwn.ModStations, "Mods", new[] { nameof(PacingBlock.modStations) }),
            (PreviewFixtureOwn.Armories, "Armories", new[] { nameof(PacingBlock.armories) }),
            (PreviewFixtureOwn.Field, "Field", new[] { nameof(PacingBlock.field) }),
        };

        private static float Line => EditorGUIUtility.singleLineHeight;

        private static float Gap => EditorGUIUtility.standardVerticalSpacing;

        private static SerializedObject cachedPacing;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var own = (PreviewFixtureOwn)property.FindPropertyRelative(nameof(PreviewFixture.own)).intValue;
            var values = property.FindPropertyRelative(nameof(PreviewFixture.values));
            var linked = SourcePacing(property);
            var height = 2f * Line + Gap;
            foreach (var field in Fields)
                height += Gap + BlockHeight(own, field, values, linked);
            return height + Gap + Line;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var indent = EditorGUI.indentLevel;
            var rect = EditorGUI.IndentedRect(position);
            EditorGUI.indentLevel = 0;
            var own = property.FindPropertyRelative(nameof(PreviewFixture.own));
            var values = property.FindPropertyRelative(nameof(PreviewFixture.values));
            try
            {
                EditorGUI.PropertyField(Take(ref rect, Line), property.FindPropertyRelative(nameof(PreviewFixture.layout)));
                rect.y += Gap;
                EditorGUI.PropertyField(Take(ref rect, Line), property.FindPropertyRelative(nameof(PreviewFixture.pacing)));
                var linked = SourcePacing(property);
                var pacingName = linked == null ? null : linked.serializedObject.targetObject.name;
                var flags = (PreviewFixtureOwn)own.intValue;
                foreach (var field in Fields)
                {
                    rect.y += Gap;
                    var line = Take(ref rect, BlockHeight(flags, field, values, linked));
                    var ticked = Toggle(ref line, own, ref flags, field.flag);
                    if (!ticked && linked == null)
                    {
                        Disabled(line, $"{field.label} from the pacing asset");
                        continue;
                    }
                    DrawBlock(line, ticked ? values : linked, field.names,
                        ticked ? field.label : $"{field.label} from {pacingName}", !ticked);
                }
                rect.y += Gap;
                var locale = property.FindPropertyRelative(nameof(PreviewFixture.locale));
                EditorGUI.PropertyField(Take(ref rect, Line), locale, new GUIContent("Sky", locale.tooltip));
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                EditorGUI.EndProperty();
            }
        }

        private static bool Toggle(ref Rect line, SerializedProperty own, ref PreviewFixtureOwn flags, PreviewFixtureOwn flag)
        {
            var toggle = new Rect(line.x, line.y, ToggleWidth, Line);
            var ticked = (flags & flag) != 0;
            GUI.Label(toggle, new GUIContent(string.Empty, OwnTooltip));
            var next = EditorGUI.Toggle(toggle, ticked);
            if (next != ticked)
            {
                flags = next ? flags | flag : flags & ~flag;
                own.intValue = (int)flags;
            }
            line.x += ToggleWidth + Gap;
            line.width -= ToggleWidth + Gap;
            return next;
        }

        private static void Disabled(Rect line, string text)
        {
            EditorGUI.BeginDisabledGroup(true);
            EditorGUI.LabelField(line, text);
            EditorGUI.EndDisabledGroup();
        }

        private static float BlockHeight(PreviewFixtureOwn own,
            (PreviewFixtureOwn flag, string label, string[] names) field, SerializedProperty values,
            SerializedProperty linked)
        {
            var ticked = (own & field.flag) != 0;
            if (!ticked && linked == null) return Line;
            var source = ticked ? values : linked;
            var height = 0f;
            for (var i = 0; i < field.names.Length; i++)
            {
                if (i > 0) height += Gap;
                height += EditorGUI.GetPropertyHeight(source.FindPropertyRelative(field.names[i]), true);
            }
            return height;
        }

        private static void DrawBlock(Rect rect, SerializedProperty source, string[] names, string caption, bool disabled)
        {
            EditorGUI.BeginDisabledGroup(disabled);
            var y = rect.y;
            for (var i = 0; i < names.Length; i++)
            {
                var property = source.FindPropertyRelative(names[i]);
                var height = EditorGUI.GetPropertyHeight(property, true);
                var line = new Rect(rect.x, y, rect.width, height);
                var text = i == 0 ? caption : ObjectNames.NicifyVariableName(names[i]);
                EditorGUI.PropertyField(line, property, new GUIContent(text, property.tooltip), true);
                y += height + Gap;
            }
            EditorGUI.EndDisabledGroup();
        }

        // The block of the fixture's pacing asset; null when it names none.
        private static SerializedProperty SourcePacing(SerializedProperty property)
        {
            var pacing = property.FindPropertyRelative(nameof(PreviewFixture.pacing)).objectReferenceValue as SectorPacing;
            if (!pacing) return null;
            if (cachedPacing == null || cachedPacing.targetObject != pacing)
            {
                cachedPacing?.Dispose();
                cachedPacing = new SerializedObject(pacing);
            }
            else
                cachedPacing.Update();
            return cachedPacing.FindProperty(nameof(SectorPacing.block));
        }

        private static Rect Take(ref Rect rect, float height)
        {
            var line = new Rect(rect.x, rect.y, rect.width, height);
            rect.y += height;
            return line;
        }
    }
}
