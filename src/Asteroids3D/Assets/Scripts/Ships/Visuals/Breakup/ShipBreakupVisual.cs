using System;
using System.Collections.Generic;
using System.Linq;
using Damage;
using Ships.Damage;
using Ships.Presentation;
using Ships.Registry;
using UnityEngine;
using UnityEngine.SceneManagement;
using Utils;

namespace Ships.Visuals.Breakup
{
    public sealed class ShipBreakupVisual : MonoBehaviour, IShipVisual, IWearsLivery
    {
        [SerializeField] private Transform hull;
        [SerializeField] private ShipBreakupDebris debrisPrefab;
        [SerializeField] private Transform[] poseSources = Array.Empty<Transform>();
        [SerializeField] private DeathFeelProfile feel;
        private Rigidbody body;
        private ShipVisualRig rig;
        private Material[] authoredPaint;
        private IDamageEvents source;
        private ShipBreakupDebris reserved;
        private bool subscribed;

        private void Awake()
        {
            body = GetComponentInParent<Rigidbody>();
            rig = GetComponentInParent<ShipVisualRig>(true);
            if (!hull || !debrisPrefab || !feel || !rig)
                throw new InvalidOperationException("Ship breakup requires an intact hull, debris prefab, death feel profile and visual rig.");
            if (poseSources.Length != debrisPrefab.PoseCount)
                throw new InvalidOperationException("Ship breakup pose sources must match the debris pose roots.");
            foreach (var pose in poseSources)
                if (!pose)
                    throw new InvalidOperationException("Ship breakup requires every authored pose source.");

            authoredPaint = SilhouettePaint();
        }

        public void Bind(in ShipView view)
        {
            if (!body)
                throw new InvalidOperationException("Ship breakup requires the ship Rigidbody above its visual rig.");
            Unsubscribe();
            source = view.Damage;
            if (!isActiveAndEnabled) return;
            PrepareDebris();
            Subscribe();
        }

        private void OnEnable()
        {
            hull.gameObject.SetActive(true);
            if (source != null) PrepareDebris();
            Subscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (subscribed || source == null) return;
            source.OnDeath += OnDeath;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            source.OnDeath -= OnDeath;
            subscribed = false;
        }

        private void OnDeath(ShipId victim, DamageInfo hit)
        {
            var debris = reserved;
            reserved = null;
            debris.transform.SetPositionAndRotation(hull.position, hull.rotation);
            SceneManager.MoveGameObjectToScene(debris.gameObject, gameObject.scene);
            debris.transform.localScale = hull.lossyScale;
            debris.gameObject.SetActive(true);
            debris.Play(body.linearVelocity, poseSources, feel);
            hull.gameObject.SetActive(false);
        }

        private void PrepareDebris()
        {
            if (reserved) return;
            reserved = Instantiate(debrisPrefab, hull.position, hull.rotation);
            SceneManager.MoveGameObjectToScene(reserved.gameObject, gameObject.scene);
            reserved.gameObject.SetActive(false);
            reserved.PreparePaint(WornPaint());
            SimplePool<PooledVFX>.Warm(feel.DebrisExplosion, 4);
        }

        public void Wear(in ShipLivery livery)
        {
            if (reserved) reserved.PreparePaint(WornPaint());
        }

        private void OnDestroy()
        {
            if (reserved) Destroy(reserved.gameObject);
        }

        private Dictionary<Material, Material> WornPaint()
        {
            var worn = new Dictionary<Material, Material>();
            var now = SilhouettePaint();
            for (var i = 0; i < now.Length; i++)
                worn[authoredPaint[i]] = now[i];
            return worn;
        }

        private Material[] SilhouettePaint() =>
            rig.Silhouette.SelectMany(surface => surface.sharedMaterials).ToArray();
    }
}
