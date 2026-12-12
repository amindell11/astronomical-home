using System;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Preview.Sectors
{
    internal sealed class SectorDesignRockPreview
    {
        private const int BufferCells = 3;
        private const int MaxCellsPerAxis = 96;
        private const int CellsPerRepaint = 128;
        private const int MaxRocks = 6000;
        private const int Segments = 12;

        private readonly List<FieldAsteroidSpec> cell = new();
        private readonly List<Vector3> lines = new();
        private Vector3[] renderedLines = Array.Empty<Vector3>();
        private AsteroidFieldLayout layout;
        private RectInt cells;
        private Vector2Int cursor;
        private int rockCount;
        private Vector3 origin;
        private int seed;
        private bool dirty = true;
        private double readyAt;

        internal bool Limited { get; private set; }
        internal string Error { get; private set; }

        internal void Invalidate()
        {
            dirty = true;
            readyAt = EditorApplication.timeSinceStartup + 0.12;
        }

        internal void Draw(SceneView view, Sector sector, AsteroidFieldSpawner spawner, int designSeed)
        {
            if (seed != designSeed)
            {
                seed = designSeed;
                Invalidate();
            }

            if (dirty && EditorApplication.timeSinceStartup >= readyAt)
            {
                Error = null;
                Limited = false;
                try
                {
                    layout = spawner.PreviewLayout(sector, seed);
                }
                catch (ArgumentException error)
                {
                    layout = null;
                    Error = error.Message;
                }
                origin = sector.transform.TransformPoint((Vector3)spawner.PreviewOrigin(sector));
                dirty = false;
                cells = default;
                ClearGeometry();
            }

            if (!dirty && layout != null)
            {
                var camera = view.camera;
                var plane = new Plane(GamePlane.Normal, origin);
                var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (var i = 0; i < 4; i++)
                {
                    var ray = camera.ViewportPointToRay(new Vector3(i & 1, (i >> 1) & 1, 0f));
                    if (!plane.Raycast(ray, out var distance)) return;
                    var point = GamePlane.WorldDirToPlane(ray.GetPoint(distance) - origin);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }

                var first = layout.CellOf(min);
                var last = layout.CellOf(max);
                var width = last.x - first.x + 1;
                var height = last.y - first.y + 1;
                var wanted = new RectInt(first.x, first.y, width, height);
                var buffered = new RectInt(first.x - BufferCells, first.y - BufferCells,
                    width + 2 * BufferCells, height + 2 * BufferCells);
                var bounded = BoundCells(buffered);
                Limited = bounded.width < width || bounded.height < height;
                if (cells != bounded && (rockCount >= MaxRocks || !Contains(cells, wanted)))
                {
                    cells = bounded;
                    cursor = cells.min;
                    ClearGeometry();
                }
                Generate();
                Limited |= rockCount >= MaxRocks;
            }

            using (new Handles.DrawingScope(new Color(0.78f, 0.82f, 0.88f, 0.54f)))
            {
                var previous = Handles.zTest;
                Handles.zTest = CompareFunction.Always;
                Handles.DrawLines(renderedLines);
                Handles.zTest = previous;
            }

            if (dirty || layout != null && cursor.y < cells.yMax && rockCount < MaxRocks) view.Repaint();
        }

        internal static RectInt BoundCells(RectInt requested)
        {
            var width = Mathf.Min(requested.width, MaxCellsPerAxis);
            var height = Mathf.Min(requested.height, MaxCellsPerAxis);
            return new RectInt(requested.x + (requested.width - width) / 2,
                requested.y + (requested.height - height) / 2, width, height);
        }

        private static bool Contains(RectInt outer, RectInt inner) =>
            outer.xMin <= inner.xMin && outer.yMin <= inner.yMin &&
            outer.xMax >= inner.xMax && outer.yMax >= inner.yMax;

        private void ClearGeometry()
        {
            rockCount = 0;
            lines.Clear();
            renderedLines = Array.Empty<Vector3>();
        }

        private void Generate()
        {
            var firstRock = rockCount;
            for (var i = 0; i < CellsPerRepaint && cursor.y < cells.yMax && rockCount < MaxRocks; i++)
            {
                cell.Clear();
                layout.GenerateCell(cursor.x, cursor.y, cell);
                foreach (var spec in cell)
                {
                    if (rockCount == MaxRocks) break;
                    var radius = layout.HullReach(spec);
                    var center = origin + GamePlane.PlaneDirToWorld(spec.PlanePosition);
                    for (var side = 0; side < Segments; side++)
                    {
                        lines.Add(center + GamePlane.PlaneDirToWorld(UnitCircle[side] * radius));
                        lines.Add(center + GamePlane.PlaneDirToWorld(UnitCircle[side + 1] * radius));
                    }
                    rockCount++;
                }

                cursor.x++;
                if (cursor.x < cells.xMax) continue;
                cursor.x = cells.xMin;
                cursor.y++;
            }

            if (rockCount != firstRock) renderedLines = lines.ToArray();
        }

        private static readonly Vector2[] UnitCircle = MakeUnitCircle();

        private static Vector2[] MakeUnitCircle()
        {
            var result = new Vector2[Segments + 1];
            for (var i = 0; i <= Segments; i++)
            {
                var angle = i * (2f * Mathf.PI / Segments);
                result[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            return result;
        }
    }
}
