using System;
using System.Collections.Generic;
using Substrate.Services.Locales;
using UnityEngine;
using Utils;

namespace Substrate.Sectors.Elements.Scenery
{
    /// <summary>
    /// The field seed distributes rocks around authored cluster centers. Wreck placements stay fixed across seeds.
    /// </summary>
    [CreateAssetMenu(fileName = "Scenery", menuName = "Sector/Scenery")]
    public class SectorScenery : ScriptableObject
    {
        private const float DepthJitter = 0.05f;
        private const float MaxDepth = 0.95f;

        [Tooltip("Rock silhouettes the clusters draw from; each rock picks one from the sector's seed. Needs at least one when any cluster is listed.")]
        public Sprite[] rocks = Array.Empty<Sprite>();

        [Tooltip("The one material every piece draws with: a sprite-compatible, alpha-blended shader that honours vertex colour, queued between the sky layers and the foreground nebula (2985).")]
        public Material material;

        [Tooltip("Colour a piece at depth 0 is multiplied by. Darker and less saturated reads as further from the playable rocks.")]
        public Color tint = new(0.35f, 0.35f, 0.4f, 1f);

        [Tooltip("Colour a piece fades toward as its depth approaches 1; a piece's colour is the blend of tint and haze at its depth. Pick it near the locale's sky so far pieces sink into it.")]
        public Color haze = new(0.1f, 0.12f, 0.16f, 1f);

        [Tooltip("Tint and haze for one locale's sectors, replacing the pair above there. A locale not listed uses the pair above.")]
        public LocaleTint[] localeTints = Array.Empty<LocaleTint>();

        [Tooltip("Orthographic half-height in world units at which pieces appear at their authored size. Use the flight camera's base zoom. Farther pieces shrink less when it zooms out.")]
        [Min(0.01f)] public float zoomReference = 15f;

        [Tooltip("Rock groups placed around fixed centers; the sector's seed picks each rock's sprite, offset, size and roll.")]
        public RockCluster[] clusters = Array.Empty<RockCluster>();

        [Tooltip("Wreck silhouettes placed exactly where authored, the same in every run.")]
        public Wreck[] wrecks = Array.Empty<Wreck>();

        public SceneryPiece[] Lay(int seed, LocaleSky locale)
        {
            var (near, far) = ColoursFor(locale);
            var pieces = new List<SceneryPiece>();
            for (var c = 0; c < clusters.Length; c++)
            {
                var cluster = clusters[c];
                if (cluster.count == 0) continue;
                if (rocks.Length == 0)
                    throw new InvalidOperationException($"Scenery '{name}' lists rock clusters and no rock sprites.");
                if (cluster.size.x <= 0f || cluster.size.y < cluster.size.x)
                    throw new InvalidOperationException($"Scenery '{name}' cluster {c} needs a positive size range ordered smallest to largest.");
                var random = new DeterministicRandom(DeterministicRandom.Hash(seed, c, 0x5CE7E));
                for (var r = 0; r < cluster.count; r++)
                {
                    var sprite = rocks[random.RangeInt(rocks.Length)];
                    if (!sprite) throw new InvalidOperationException($"Scenery '{name}' lists an empty rock sprite.");
                    var offset = random.Direction2() * (Mathf.Sqrt(random.NextFloat()) * cluster.radius);
                    var size = random.Range(cluster.size.x, cluster.size.y);
                    var roll = random.Range(0f, 360f);
                    var depth = Mathf.Clamp(cluster.depth + random.Range(-DepthJitter, DepthJitter), 0f, MaxDepth);
                    pieces.Add(new SceneryPiece(sprite, cluster.center + offset, depth, size / LongestSide(sprite), roll,
                        Color.Lerp(near, far, depth)));
                }
            }
            foreach (var wreck in wrecks)
            {
                if (!wreck.sprite) throw new InvalidOperationException($"Scenery '{name}' lists a wreck without a sprite.");
                pieces.Add(new SceneryPiece(wreck.sprite, wreck.position, wreck.depth, wreck.size / LongestSide(wreck.sprite),
                    wreck.roll, wreck.useSpriteColours ? Color.white : Color.Lerp(near, far, wreck.depth)));
            }
            return pieces.ToArray();
        }

        private (Color near, Color far) ColoursFor(LocaleSky locale)
        {
            foreach (var entry in localeTints)
                if (entry.locale && entry.locale == locale)
                    return (entry.tint, entry.haze);
            return (tint, haze);
        }

        private static float LongestSide(Sprite sprite)
        {
            var extent = sprite.bounds.size;
            return Mathf.Max(extent.x, extent.y);
        }
    }

    [Serializable]
    public struct RockCluster
    {
        [Tooltip("Middle of the group, in plane units from the asteroid field's origin.")]
        public Vector2 center;

        [Tooltip("Maximum distance in plane units from the cluster center. A larger radius spreads the same rocks farther apart.")]
        [Min(0f)] public float radius;

        [Tooltip("Number of background rocks this group scatters inside its radius. Lower counts leave more open sky.")]
        [Min(0)] public int count;

        [Tooltip("Share of the camera's travel the group follows, 0 to 0.95: 0 moves like the playable rocks, 0.9 barely moves on screen. Also sets how far its colour fades toward haze. Each rock varies it by up to 0.05.")]
        [Range(0f, 0.95f)] public float depth;

        [Tooltip("Smallest and largest rock, measured along its longest side in world units at reference zoom. Set both to the same positive value for a fixed size.")]
        public Vector2 size;
    }

    [Serializable]
    public struct Wreck
    {
        [Tooltip("Silhouette drawn at this placement. Its proportions are preserved when scaled to the chosen size.")]
        public Sprite sprite;

        [Tooltip("Where the wreck sits, in plane units from the asteroid field's origin, at the camera's rest.")]
        public Vector2 position;

        [Tooltip("Share of the camera's travel the wreck follows, 0 to 0.95: 0 moves like the playable rocks, 0.9 barely moves on screen. Also sets how far its colour fades toward haze.")]
        [Range(0f, 0.95f)] public float depth;

        [Tooltip("Length of the wreck's longest side in world units at the reference zoom; 10 to 18 reads as a hulk behind the ships.")]
        [Min(0.01f)] public float size;

        [Tooltip("Rotation of the silhouette about the camera axis, in degrees.")]
        public float roll;

        [Tooltip("Draw the sprite in its own colours, bypassing scenery tint and haze.")]
        public bool useSpriteColours;
    }

    [Serializable]
    public struct LocaleTint
    {
        [Tooltip("Locale prefab whose sky uses this tint and haze in the sector.")]
        public LocaleSky locale;

        [Tooltip("Colour a piece at depth 0 is multiplied by in this locale's sectors.")]
        public Color tint;

        [Tooltip("Colour pieces fade toward with depth in this locale's sectors; pick it near the locale's sky.")]
        public Color haze;
    }

    public readonly struct SceneryPiece
    {
        public readonly Sprite Sprite;
        public readonly Vector2 Position;
        public readonly float Depth;
        public readonly float Scale;
        public readonly float Roll;
        public readonly Color Colour;

        public SceneryPiece(Sprite sprite, Vector2 position, float depth, float scale, float roll, Color colour)
        {
            Sprite = sprite;
            Position = position;
            Depth = depth;
            Scale = scale;
            Roll = roll;
            Colour = colour;
        }
    }
}
