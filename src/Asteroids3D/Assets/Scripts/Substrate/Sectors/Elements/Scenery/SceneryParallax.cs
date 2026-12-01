using System;
using Substrate.Services.Locales;
using UnityEngine;
using UnityEngine.Rendering;

namespace Substrate.Sectors.Elements.Scenery
{
    /// <summary>
    /// Flight and jump-backdrop cameras can view the same sector at different positions and zooms.
    /// Each places the sky sprites for its own view immediately before rendering.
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
            if (!scenery.material) throw new InvalidOperationException($"Scenery '{scenery.name}' needs a sprite material.");
            var laid = scenery.Lay(seed, locale);
            var root = new GameObject($"Scenery ({scenery.name})") { layer = LayerIds.Sky };
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            var parallax = root.AddComponent<SceneryParallax>();
            parallax.Initialize(laid, scenery.material, scenery.zoomReference);
            return parallax;
        }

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
                sprite.sharedMaterial = material;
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
            if ((camera.cullingMask & (1 << LayerIds.Sky)) == 0) return;
            if (camera.cameraType != CameraType.Game)
            {
                Place(Vector2.zero, 1f);
                return;
            }
            var travel = GamePlane.WorldPointToPlane(camera.transform.position) -
                         GamePlane.WorldPointToPlane(transform.position);
            Place(travel, camera.orthographic ? camera.orthographicSize / zoomReference : 1f);
        }

        private void Place(Vector2 travel, float zoom)
        {
            var origin = transform.position;
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                var plane = Project(piece.Position, piece.Depth, travel, zoom);
                bodies[i].position = origin + GamePlane.PlaneDirToWorld(plane) +
                                     GamePlane.Normal * (NearDistance + piece.Depth * DepthDistance);
                bodies[i].localScale = Vector3.one * (piece.Scale * Mathf.Pow(zoom, piece.Depth));
            }
        }

        // Orthographic cameras need screen offsets and sprite size to share the same zoom exponent.
        internal static Vector2 Project(Vector2 rest, float depth, Vector2 travel, float zoom) =>
            travel + (rest - travel * (1f - depth)) * Mathf.Pow(zoom, depth);
    }
}
