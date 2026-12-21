using Combat.Targeting;
using Ships.Presentation;
using Substrate;
using UnityEngine;

namespace Ships.Visuals
{
    /// <summary>
    /// Draws the ship's chassis silhouette on its rig's minimap quad. An enemy's marker moves to the
    /// enemy minimap layer and hides while its ship is concealed.
    /// </summary>
    public class MinimapShipMarker : MonoBehaviour, IShipVisual
    {
        // The minimap passes override the material with UI/Default, which samples _MainTex.
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private Renderer marker;
        private LockChannel enemyLock;
        private Vector3 authoredScale;

        public bool Pulsing { get; set; }

        private void Awake()
        {
            marker = GetComponent<Renderer>();
            authoredScale = transform.localScale;
        }

        public void Bind(in ShipView view)
        {
            var block = new MaterialPropertyBlock();
            block.SetTexture(MainTexId, ShipSilhouette.Of(view.Root));
            marker.SetPropertyBlock(block);
            if (view.IsPlayer) return;
            enemyLock = view.Lock;
            gameObject.layer = LayerIds.MinimapEnemy;
        }

        private void LateUpdate()
        {
            if (enemyLock != null) marker.enabled = !enemyLock.IsConcealed;
            if (Pulsing) transform.localScale = authoredScale * (1f + .6f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)));
            else if (transform.localScale != authoredScale) transform.localScale = authoredScale;
        }
    }
}
