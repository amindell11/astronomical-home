using Asteroids.Fields.Core;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Sectors
{
    internal static class SectorDesignShapes
    {
        internal static FieldShapeKind Kind(SerializedProperty shape) =>
            (FieldShapeKind)shape.FindPropertyRelative(nameof(FieldShape.kind)).enumValueIndex;

        internal static SerializedProperty Points(SerializedProperty shape) =>
            shape.FindPropertyRelative(nameof(FieldShape.points));

        internal static SerializedProperty Name(SerializedProperty shape) =>
            shape.FindPropertyRelative(nameof(FieldShape.name));

        internal static SerializedProperty Radius(SerializedProperty shape) =>
            shape.FindPropertyRelative(nameof(FieldShape.radius));

        internal static int Add(SerializedProperty shapes, FieldShapeKind kind, Vector2 center)
        {
            var index = shapes.arraySize++;
            var shape = shapes.GetArrayElementAtIndex(index);
            var points = kind switch
            {
                FieldShapeKind.Region => new[]
                {
                    center + new Vector2(-12, -12), center + new Vector2(12, -12),
                    center + new Vector2(12, 12), center + new Vector2(-12, 12)
                },
                FieldShapeKind.Path => new[] { center, center + Vector2.right * 24f },
                _ => new[] { center }
            };

            Name(shape).stringValue = kind.ToString();
            shape.FindPropertyRelative(nameof(FieldShape.kind)).enumValueIndex = (int)kind;
            var vertices = Points(shape);
            vertices.arraySize = points.Length;
            for (var i = 0; i < points.Length; i++)
                vertices.GetArrayElementAtIndex(i).vector2Value = points[i];
            Radius(shape).floatValue = kind == FieldShapeKind.Clearing ? 12f : 6f;
            shape.FindPropertyRelative(nameof(FieldShape.feather)).floatValue = 0f;
            shape.FindPropertyRelative(nameof(FieldShape.density)).floatValue = kind == FieldShapeKind.Region ? 0.5f : 0f;
            return index;
        }

        internal static int Duplicate(SerializedProperty shapes, int index)
        {
            shapes.InsertArrayElementAtIndex(index + 1);
            var original = shapes.GetArrayElementAtIndex(index);
            var copy = shapes.GetArrayElementAtIndex(index + 1);
            Name(copy).stringValue = Name(original).stringValue + " copy";
            copy.FindPropertyRelative(nameof(FieldShape.kind)).enumValueIndex = (int)Kind(original);
            Radius(copy).floatValue = Radius(original).floatValue;
            copy.FindPropertyRelative(nameof(FieldShape.density)).floatValue =
                original.FindPropertyRelative(nameof(FieldShape.density)).floatValue;
            copy.FindPropertyRelative(nameof(FieldShape.feather)).floatValue =
                original.FindPropertyRelative(nameof(FieldShape.feather)).floatValue;
            var source = Points(original);
            var points = Points(copy);
            points.arraySize = source.arraySize;
            for (var i = 0; i < points.arraySize; i++)
                points.GetArrayElementAtIndex(i).vector2Value =
                    source.GetArrayElementAtIndex(i).vector2Value + new Vector2(4, 4);
            return index + 1;
        }

        internal static void Translate(SerializedProperty points, Vector2 offset)
        {
            for (var i = 0; i < points.arraySize; i++)
                points.GetArrayElementAtIndex(i).vector2Value += offset;
        }

        internal static Vector2 Center(SerializedProperty points)
        {
            var sum = Vector2.zero;
            for (var i = 0; i < points.arraySize; i++)
                sum += points.GetArrayElementAtIndex(i).vector2Value;
            return sum / points.arraySize;
        }

        internal static void AddVertex(SerializedProperty shape, Vector2 point)
        {
            var points = Points(shape);
            var index = points.arraySize;
            if (Kind(shape) == FieldShapeKind.Region && points.arraySize > 1)
            {
                var nearest = float.PositiveInfinity;
                for (var i = 0; i < points.arraySize; i++)
                {
                    var a = points.GetArrayElementAtIndex(i).vector2Value;
                    var b = points.GetArrayElementAtIndex((i + 1) % points.arraySize).vector2Value;
                    var segment = b - a;
                    var t = segment.sqrMagnitude > 0f
                        ? Mathf.Clamp01(Vector2.Dot(point - a, segment) / segment.sqrMagnitude)
                        : 0f;
                    var distance = (point - (a + segment * t)).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    index = i + 1;
                }
            }
            points.InsertArrayElementAtIndex(index);
            points.GetArrayElementAtIndex(index).vector2Value = point;
        }
    }
}
