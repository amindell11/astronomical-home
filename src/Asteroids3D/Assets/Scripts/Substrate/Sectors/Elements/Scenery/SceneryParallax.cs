using System;
using Substrate.Services.Locales;
using UnityEngine;
using UnityEngine.Rendering;

namespace Substrate.Sectors.Elements.Scenery
{
    /// <summary>
    /// Draws a <see cref="SectorScenery"/>'s pieces as sprites on the <c>Sky</c> layer below the flight plane. The
    /// flight camera is orthographic, so depth reads only through relative motion: before each camera renders, every
    /// piece is re-placed to follow its depth's share of that camera's travel and to resist zoom by the same share.
    /// Placing per camera keeps snaps, sector offsets and offscreen backdrop renders consistent with no update order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneryParallax : MonoBehaviour
    {
        // Behind every playable rock and within the flight camera's far clip.
        private const float NearDistance = 20f;
        private const float DepthDistance = 600f;

        private SceneryPiece[] pieces = Array.Empty<SceneryPiece>();
        private Transform[] bodies = Array.Empty<Transform>();
        private float zoomReference = 1f;

        public static SceneryParallax Raise(SectorScenery scenery, int seed, LocaleSky locale, Transform parent,
            Vector3 origin)
        {
            if (!scenery) throw new ArgumentNullException(nameof(scenery));
            var root = new GameObject($"Scenery ({scenery.name})") { layer = LayerIds.Sky };
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            var parallax = root.AddComponent<SceneryParallax>();
            parallax.Initialize(scenery.Lay(seed, locale), scenery.material, scenery.zoomReference);
            return parallax;
        }

        internal int Count => bodies.Length;

        internal Transform Body(int index) => bodies[index];

        private void Initialize(SceneryPiece[] laid, Material material, float reference)
        {
            pieces = laid;
            zoomReference = reference;
            bodies = new Transform[laid.Length];
            for (var i = 0; i < laid.Length; i++)
            {
                var piece = laid[i];
                var body = new GameObject(piece.Sprite.name) { layer = LayerIds.Sky };
                body.transform.SetParent(transform, false);
                body.transform.rotation = Quaternion.AngleAxis(piece.Roll, GamePlane.Normal);
                var sprite = body.AddComponent<SpriteRenderer>();
                sprite.sprite = piece.Sprite;
                sprite.color = piece.Colour;
                if (material) sprite.sharedMaterial = material;
                sprite.shadowCastingMode = ShadowCastingMode.Off;
                sprite.receiveShadows = false;
                bodies[i] = body.transform;
            }
            Place(Vector2.zero, 1f);
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Follow;

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Follow;

        private void Follow(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game)
            {
                Place(Vector2.zero, 1f);
                return;
            }
            var travel = GamePlane.WorldPointToPlane(camera.transform.position) -
                         GamePlane.WorldPointToPlane(transform.position);
            Place(travel, camera.orthographic ? camera.orthographicSize / zoomReference : 1f);
        }

        /// <param name="travel">The camera's plane position relative to this scenery's origin.</param>
        /// <param name="zoom">The camera's orthographic size over the reference size.</param>
        internal void Place(Vector2 travel, float zoom)
        {
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                var plane = Project(piece.Position, piece.Depth, travel, zoom);
                bodies[i].position = transform.position + GamePlane.PlaneDirToWorld(plane) +
                                     GamePlane.Normal * (NearDistance + piece.Depth * DepthDistance);
                bodies[i].localScale = Vector3.one * (piece.Scale * Mathf.Pow(zoom, piece.Depth));
            }
        }

        /// <summary>
        /// Where a piece at rest position <paramref name="rest"/> draws, relative to the origin: depth 0 stays put,
        /// depth 1 would ride the screen, and its offset from the camera grows with zoom by zoom^depth.
        /// </summary>
        internal static Vector2 Project(Vector2 rest, float depth, Vector2 travel, float zoom) =>
            travel + (rest - travel * (1f - depth)) * Mathf.Pow(zoom, depth);
    }
}
