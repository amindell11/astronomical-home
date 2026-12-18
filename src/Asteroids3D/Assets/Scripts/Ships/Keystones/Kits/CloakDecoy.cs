using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Damage;
using Substrate;
using Substrate.Presentation;
using Substrate.Services.Projectiles;
using UnityEngine;
using Utils;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// The hologram takes enemy fire but has no ship identity. It copies its owner's hull appearance
    /// after the stealth veil has updated, so both ships share the same flicker.
    /// </summary>
    [DefaultExecutionOrder(1)]
    public sealed class CloakDecoy : MonoBehaviour, IDamageable, IPresentationPart, IReleasable
    {
        private readonly List<(Renderer Source, Renderer Copy)> surfaces = new();
        private Rigidbody body;
        private SphereCollider hitCollider;
        private MaterialPropertyBlock block;
        private Transform visualRoot;
        private Ship owner;
        private IProjectileService projectiles;
        private IonBlast blastPrefab;
        private IReadOnlyList<(Renderer Renderer, Mesh Mesh)> hull;
        private Action<bool> onEnded;
        private Vector2 initialVelocity;
        private Vector2 cruiseVelocity;
        private Quaternion initialRotation;
        private Quaternion cruiseRotation;
        private float transitionSeconds;
        private float elapsed;
        private bool live;
        private bool presentationVisible = true;

        public event Action Released;

        public bool LetsShotsPass => live && owner.Keystone.LetsShotsPass;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            body = GetComponent<Rigidbody>();
            hitCollider = GetComponent<SphereCollider>();
            if (!body || !body.isKinematic || !hitCollider || !hitCollider.isTrigger)
                throw new InvalidOperationException($"{name} needs a kinematic rigidbody and a sphere trigger.");
            DamageableColliders.Register(this, new[] { hitCollider });
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        public void ApplyPresentation(bool visible)
        {
            presentationVisible = visible;
            if (visualRoot) visualRoot.gameObject.SetActive(visible);
        }

        internal void Launch(Ship owner, IProjectileService projectiles, IonBlast blastPrefab, float hitRadius,
            IReadOnlyList<(Renderer Renderer, Mesh Mesh)> hull, Vector2 initialVelocity, Vector2 cruiseVelocity,
            float turnDegrees, float transitionSeconds, Action<bool> onEnded)
        {
            this.owner = owner;
            this.projectiles = projectiles;
            this.blastPrefab = blastPrefab;
            this.hull = hull;
            this.initialVelocity = initialVelocity;
            this.cruiseVelocity = cruiseVelocity;
            this.transitionSeconds = transitionSeconds;
            this.onEnded = onEnded;
            hitCollider.radius = hitRadius;
            body.position = transform.position;
            body.rotation = initialRotation = transform.rotation;
            cruiseRotation = Quaternion.AngleAxis(turnDegrees, GamePlane.Normal) * initialRotation;
            elapsed = 0f;
            live = true;
        }

        public void ReturnToPoolImmediate() => End(shattered: false);

        public float TakeDamage(in DamageInfo hit)
        {
            if (hit.Amount > 0f) Shatter(hit.Attacker);
            return 0f;
        }

        internal void Shatter(Ship attacker)
        {
            if (!live || LetsShotsPass || (attacker && attacker.teamNumber == owner.teamNumber)) return;

            var blast = SimplePool<IonBlast>.Get(blastPrefab, transform.position, GamePlane.Rotation);
            projectiles.Register(blast, blast.ReturnToPoolImmediate);
            blast.Begin(new IonStallLedger(owner.teamNumber, owner, blastPrefab.StallSeconds, blastPrefab.RepeatWindow,
                blastPrefab.RepeatScale, blastPrefab.FizzleSeconds));
            End(shattered: true);
        }

        private void End(bool shattered)
        {
            if (!live) return;
            live = false;
            var ended = onEnded;
            onEnded = null;
            owner = null;
            projectiles = null;
            blastPrefab = null;
            hull = null;
            if (visualRoot)
            {
                visualRoot.gameObject.SetActive(false);
                Destroy(visualRoot.gameObject);
                visualRoot = null;
                surfaces.Clear();
            }
            Released?.Invoke();
            SimplePool<CloakDecoy>.Release(this);
            ended(shattered);
        }

        private void FixedUpdate()
        {
            if (!live) return;
            elapsed += Time.fixedDeltaTime;
            var progress = elapsed >= transitionSeconds ? 1f : elapsed / transitionSeconds;
            var velocity = Vector2.Lerp(initialVelocity, cruiseVelocity, progress);
            var next = body.position + GamePlane.PlaneDirToWorld(velocity) * Time.fixedDeltaTime;
            body.MovePosition(GamePlane.WorldPointOnPlane(next));
            body.MoveRotation(Quaternion.Slerp(initialRotation, cruiseRotation, progress));
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.layer == LayerIds.Asteroid) ReturnToPoolImmediate();
        }

        private void LateUpdate()
        {
            if (!live || !presentationVisible || LetsShotsPass) return;
            if (!visualRoot) BuildVisuals();
            foreach (var (source, copy) in surfaces)
            {
                source.GetPropertyBlock(block);
                copy.SetPropertyBlock(block);
            }
        }

        private void BuildVisuals()
        {
            visualRoot = new GameObject("Hull").transform;
            visualRoot.SetParent(transform, false);
            foreach (var (source, mesh) in hull)
            {
                var child = new GameObject(source.name);
                child.transform.SetParent(visualRoot, false);
                child.transform.localPosition = owner.transform.InverseTransformPoint(source.transform.position);
                child.transform.localRotation = Quaternion.Inverse(owner.transform.rotation) * source.transform.rotation;
                child.transform.localScale = source.transform.lossyScale;
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copy = child.AddComponent<MeshRenderer>();
                copy.sharedMaterials = source.sharedMaterials;
                copy.shadowCastingMode = source.shadowCastingMode;
                copy.receiveShadows = source.receiveShadows;
                copy.lightProbeUsage = source.lightProbeUsage;
                copy.renderingLayerMask = source.renderingLayerMask;
                surfaces.Add((source, copy));
            }
        }
    }
}
