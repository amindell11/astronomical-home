using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Ships
{
    /// <summary>
    /// Places a chassis's RCS sockets from its hull mesh: corners from the bow and stern flank
    /// extremes, roll nozzles from the mid flanks.
    /// Places only a new chassis whose sockets sit at the base's zero.
    /// </summary>
    public static class RcsPlacement
    {
        public static void Place(string chassisPrefabPath) => PrefabEdit.Apply(chassisPrefabPath, root =>
        {
            var rcs = root.transform.Find("ShipBaseRig/Thruster/Rcs");
            foreach (Transform socket in rcs)
                if (socket.localPosition != Vector3.zero)
                    throw new InvalidOperationException($"{chassisPrefabPath} already places its RCS sockets; move them in the prefab.");

            var vertices = (from filter in root.transform.Find("ShipBaseRig/Hull").GetComponentsInChildren<MeshFilter>(true)
                where filter.sharedMesh
                from vertex in filter.sharedMesh.vertices
                select root.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex))).ToList();
            if (vertices.Count == 0)
                throw new InvalidOperationException($"{chassisPrefabPath} has no hull vertices.");

            var yMin = vertices.Min(vertex => vertex.y);
            var yMax = vertices.Max(vertex => vertex.y);
            var length = yMax - yMin;
            var width = vertices.Max(vertex => vertex.x) - vertices.Min(vertex => vertex.x);
            var mid = (yMin + yMax) / 2f;

            (Vector3 left, Vector3 right) Band(float lo, float hi, string name)
            {
                var band = vertices.Where(vertex => vertex.y >= lo && vertex.y <= hi).ToList();
                if (band.Count == 0)
                    throw new InvalidOperationException($"{chassisPrefabPath} {name} band is empty.");
                return (Nudge(band.OrderBy(vertex => vertex.x).First()),
                    Nudge(band.OrderByDescending(vertex => vertex.x).First()));
            }

            Vector3 Nudge(Vector3 point)
            {
                point.x -= Mathf.Sign(point.x) * 0.03f * width;
                return point;
            }

            Vector3 Prow(float side)
            {
                var corner = vertices.Where(vertex => vertex.x * side >= 0.25f * width).ToList();
                if (corner.Count == 0)
                    throw new InvalidOperationException($"{chassisPrefabPath} has no prow corner on side {side}.");
                return corner.OrderByDescending(vertex => vertex.y).First();
            }

            void Set(string socketName, Vector3 point) =>
                rcs.Find(socketName).position = root.transform.TransformPoint(point);

            var bow = Band(yMax - 0.35f * length, yMax - 0.1f * length, "bow");
            var stern = Band(yMin + 0.1f * length, yMin + 0.35f * length, "stern");
            var flanks = Band(mid - 0.1f * length, mid + 0.1f * length, "mid");

            Set("BowLeft", bow.left);
            Set("BowForwardLeft", Prow(-1f));
            Set("BowRight", bow.right);
            Set("BowForwardRight", Prow(1f));
            Set("SternLeft", stern.left);
            Set("SternRight", stern.right);
            Set("RollLeftTop", flanks.left);
            Set("RollLeftBottom", flanks.left);
            Set("RollRightTop", flanks.right);
            Set("RollRightBottom", flanks.right);
        });
    }
}
