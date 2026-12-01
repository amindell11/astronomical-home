using System;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using UnityEngine;
using Substrate;

namespace Asteroids.Fields
{
    /// <summary>
    /// Deterministic, persistent asteroid field: a chunk-streaming manager
    /// over the procedural baseline LUT (<see cref="AsteroidFieldLayout"/>)
    /// plus the sparse override overlay (<see cref="AsteroidFieldOverlay"/>).
    /// A given spot always holds the same asteroids; destruction and damage
    /// persist for the session, everything else regenerates from the seed.
    /// </summary>
    public class UpdatingAsteroidField : AsteroidField, AI.Scanning.IObstacleField
    {
        [Tooltip("Authored layout seed for this placed field. Two sectors sharing the same settings asset still get distinct layouts by varying this.")]
        [SerializeField] internal int seed = 12345;

        [Tooltip("Static authored density zones in this sector prefab (approach channels, thinned courts, dense flank belts). Evaluated deterministically alongside the field's baseline noise.")]
        [SerializeField] internal FieldDensityZone[] densityZones = Array.Empty<FieldDensityZone>();

        public Func<Vector3> CurrentAnchorPos { internal get; set; }

        /// <summary>Headless core, exposed for tests and tooling.</summary>
        public AsteroidFieldModel Model { get; private set; }

        private Transform streamAnchor;
        private Vector2? startPointPlane;
        private float densityScale = 1f;
        private float lethalityScale = 1f;
        private Func<ExclusionVolume[]> hostExclusionsPlane;
        private Func<DensityZone[]> hostDensityZonesPlane;
        private readonly List<IReadOnlyList<AI.Scanning.DetectedObstacle>> fixedObstacleSources = new();
        internal ChunkStreamer streamer;
        internal Vector2 fieldOriginPlane;
        internal bool initialized;
        private int appliedSettingsVersion;
        private bool rebuildRequested;

        // Cached settings
        protected float loadRadius;
        protected float unloadRadius;
        private int maxSpawnsPerFrame;

        // Streaming state
        private readonly Queue<Vector2Int> loadQueue = new();
        internal readonly HashSet<Vector2Int> queuedChunks = new();
        private readonly List<FieldAsteroidSpec> chunkSpecBuffer = new();
        private int chunkSpecCursor;
        private Vector2Int inProgressChunk;
        private bool hasInProgressChunk;
        private readonly List<Vector2Int> toLoadBuffer = new();
        private readonly List<Vector2Int> toUnloadBuffer = new();

        // Live-asteroid bookkeeping (all pooled lookups; no per-frame GetComponent)
        private readonly Dictionary<AsteroidController, AsteroidId> idOf = new();
        private readonly Dictionary<AsteroidController, Vector2Int> homeChunkOf = new();
        private readonly Dictionary<Vector2Int, List<AsteroidController>> spawnedByChunk = new();
        // Pooled controllers are hooked once for their lifetime; handlers no-op when untracked.
        private readonly HashSet<AsteroidController> destructionHooked = new();

        /// <summary>
        /// The field's subject: streaming centers on it and asteroids LOD their mesh colliders against
        /// it. Who it is (player, chase evader, spectate subject) is the caller's policy. Null or
        /// destroyed: streaming falls back to the field origin and collider LOD is dropped. Called
        /// pre-Awake from <see cref="Substrate.Sectors.Elements.AsteroidFieldSpawner"/>.
        /// </summary>
        public void SetAnchor(Transform anchor)
        {
            streamAnchor = anchor;
            CurrentAnchorPos = () => SubjectPosition() ?? transform.position;
            // The sibling spawner only exists from Awake on; Start pushes the probe again then.
            if (AsteroidSpawner) AsteroidSpawner.SetAnchor(SubjectPosition);
        }

        // Collider LOD has no fallback: with no subject every asteroid keeps its full collider.
        private Vector3? SubjectPosition() =>
            streamAnchor ? GamePlane.ProjectOntoPlane(streamAnchor.position) : null;

        /// <summary>
        /// The sector's static authored start point (absolute plane space); generation carves a
        /// permanent clearing around it. Only static authored positions may feed the deterministic baseline.
        /// </summary>
        public void SetStartPoint(Vector2 absolutePlanePosition) => startPointPlane = absolutePlanePosition;

        /// <summary>
        /// Benchmark/tooling override of the authored seed. Takes effect on the next
        /// <c>InitializeField</c> (call before <c>Start</c>) or <see cref="RebuildField"/>.
        /// </summary>
        public void SetLayoutSeed(int value) => seed = value;

        /// <summary>Runtime multiplier on the authored per-cell density; same pre-rebuild contract as <see cref="SetLayoutSeed"/>.</summary>
        public void SetDensityScale(float value)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Density scale must be a positive finite multiplier.");
            densityScale = value;
        }

        /// <summary>
        /// Runtime multiplier on ship-collision damage, applied through the spawn chain (layout,
        /// pool reuse, fragments); same pre-rebuild contract as <see cref="SetLayoutSeed"/>.
        /// </summary>
        public void SetLethalityScale(float value)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Lethality scale must be a positive finite multiplier.");
            lethalityScale = value;
        }

        /// <summary>
        /// Host-declared source of no-spawn clearings (absolute plane space), read once each time the layout
        /// builds, so a host can hand it over before the clearings it reports are chosen. Same pre-rebuild
        /// contract as <see cref="SetLayoutSeed"/>. Centers derived from runtime occupancy need a full rebuild —
        /// dynamic state must never bake into the live baseline.
        /// </summary>
        public void SetExclusionVolumes(Func<ExclusionVolume[]> absolutePlaneVolumes) =>
            hostExclusionsPlane = absolutePlaneVolumes;

        /// <summary>
        /// Host-declared source of static density zones (absolute plane space), combined with any serialized
        /// <see cref="FieldDensityZone"/> components when the layout builds.
        /// </summary>
        public void SetDensityZones(Func<DensityZone[]> absolutePlaneZones) =>
            hostDensityZonesPlane = absolutePlaneZones;

        /// <summary>
        /// Host-owned circles of terrain that never moves, reported beside the field's rocks by both obstacle
        /// queries, even before the field's Start. Read on every query, so the host may fill the list after
        /// handing it over. Replaces any previously registered fixed obstacle sources.
        /// </summary>
        public void SetFixedObstacles(IReadOnlyList<AI.Scanning.DetectedObstacle> obstacles)
        {
            fixedObstacleSources.Clear();
            if (obstacles != null) fixedObstacleSources.Add(obstacles);
        }

        /// <summary>
        /// Appends another host-owned list of fixed terrain circles alongside those already registered.
        /// </summary>
        public void AddFixedObstacles(IReadOnlyList<AI.Scanning.DetectedObstacle> obstacles)
        {
            if (obstacles != null) fixedObstacleSources.Add(obstacles);
        }

        /// <summary>The ship-contact damage law this field's rocks deal, built at each layout build; default before.</summary>
        public CollisionDamageLaw DamageLaw { get; private set; }

        protected override void CacheSettings()
        {
            base.CacheSettings();

            if (!settings) return;

            loadRadius = settings.loadRadius;
            unloadRadius = settings.UnloadRadius;
            maxSpawnsPerFrame = settings.maxSpawnsPerFrame;
        }

        protected virtual void Start()
        {
            // Anchor the spawner BEFORE the initial fill: every asteroid reads it for mesh-collider LOD.
            if (AsteroidSpawner) AsteroidSpawner.SetAnchor(SubjectPosition);
            CurrentAnchorPos ??= () => transform.position;

            InitializeField();
        }

        private void InitializeField()
        {
            CacheSettings();

            var spawnSettings = AsteroidSpawner ? AsteroidSpawner.Settings : null;
            if (!settings || !spawnSettings || spawnSettings.meshInfos is not { Length: > 0 }) return;

            var meshVolumes = new float[spawnSettings.meshInfos.Length];
            for (var i = 0; i < meshVolumes.Length; i++)
                meshVolumes[i] = spawnSettings.meshInfos[i].cachedVolume;

            fieldOriginPlane = GamePlane.WorldPointToPlane(transform.position);

            var genParams = settings.BuildGenerationParams();
            genParams.AverageAsteroidsPerCell *= densityScale;
            genParams.MeshVolumes = meshVolumes;
            genParams.MeshDensity = spawnSettings.density;
            genParams.MassScaleRange = spawnSettings.massScaleRange;
            genParams.VelocityRange = spawnSettings.velocityRange;
            genParams.SpinRange = spawnSettings.spinRange;
            genParams.ExclusionVolumes = BuildExclusionVolumes();
            genParams.DensityZones = BuildDensityZones(fieldOriginPlane);

            var layout = new AsteroidFieldLayout(seed, genParams);
            Model = new AsteroidFieldModel(layout);
            streamer = new ChunkStreamer(settings.chunkSize, loadRadius, unloadRadius);

            AsteroidSpawner.PreSizePool(Mathf.CeilToInt(settings.WorstCaseLoadedCount() * densityScale));
            DamageLaw = new CollisionDamageLaw(settings.graceDeltaV, settings.damagePerDeltaV, lethalityScale,
                settings.playerRockHitCap);
            AsteroidSpawner.SetCollisionDamageLaw(DamageLaw);
            AsteroidSpawner.OnFragmentSpawned -= HandleFragmentSpawned;
            AsteroidSpawner.OnFragmentSpawned += HandleFragmentSpawned;
            appliedSettingsVersion = settings.Version;
            rebuildRequested = false;
            initialized = true;

            // Initial fill is synchronous (unbudgeted), like the old field's Start-time spawn burst.
            StepStreaming(int.MaxValue);
        }

        /// <summary>
        /// The start point is static and authored, so it is safe to bake as a
        /// generation-time cull (a persistent clearing); host clearings ride the
        /// same mechanism. Spec positions are field-relative; both sources
        /// arrive in absolute plane space.
        /// </summary>
        private ExclusionVolume[] BuildExclusionVolumes()
        {
            var startCount = startPointPlane.HasValue && settings.startClearRadius > 0f ? 1 : 0;
            var host = hostExclusionsPlane?.Invoke();
            var hostCount = host?.Length ?? 0;
            if (startCount + hostCount == 0) return null;

            var volumes = new ExclusionVolume[startCount + hostCount];
            if (startCount > 0)
                volumes[0] = new ExclusionVolume { Center = startPointPlane.Value - fieldOriginPlane, Radius = settings.startClearRadius };
            for (var i = 0; i < hostCount; i++)
                volumes[startCount + i] = new ExclusionVolume
                {
                    Center = host[i].Center - fieldOriginPlane,
                    Radius = host[i].Radius
                };
            return volumes;
        }

        internal DensityZone[] BuildDensityZones(Vector2 originPlane)
        {
            var authoredCount = 0;
            if (densityZones != null)
                for (var i = 0; i < densityZones.Length; i++)
                    if (densityZones[i] && densityZones[i].isActiveAndEnabled)
                        authoredCount++;

            var host = hostDensityZonesPlane?.Invoke();
            var hostCount = host?.Length ?? 0;
            if (authoredCount + hostCount == 0) return null;

            var zones = new DensityZone[authoredCount + hostCount];
            var cursor = 0;
            if (densityZones != null)
            {
                for (var i = 0; i < densityZones.Length; i++)
                {
                    var zone = densityZones[i];
                    if (!zone || !zone.isActiveAndEnabled) continue;
                    var abs = zone.ToAbsoluteDensityZone();
                    abs.Center -= originPlane;
                    abs.End -= originPlane;
                    zones[cursor++] = abs;
                }
            }

            for (var i = 0; i < hostCount; i++)
            {
                var abs = host[i];
                abs.Center -= originPlane;
                abs.End -= originPlane;
                zones[cursor++] = abs;
            }
            return zones;
        }

        /// <summary>
        /// Live-tuning support: tears everything down (including the overlay —
        /// stable IDs are derived from the layout, so edits invalidate it) and
        /// regenerates from the current settings/seed. Triggered automatically
        /// when the settings asset or seed is edited in the inspector.
        /// </summary>
        [ContextMenu("Rebuild Field")]
        public void RebuildField()
        {
            if (!initialized) return;
            DespawnAll();
            initialized = false;
            InitializeField();
        }

        private void OnValidate()
        {
            // Editor-only Unity message; covers inspector edits to component
            // fields (seed, toggles). Cleared by InitializeField so the
            // load-time OnValidate never triggers a spurious rebuild.
            rebuildRequested = true;
        }

        private void OnDestroy()
        {
            if (AsteroidSpawner) AsteroidSpawner.OnFragmentSpawned -= HandleFragmentSpawned;
        }

        private void Update()
        {
            if (!initialized) return;
            if (rebuildRequested || (settings && settings.Version != appliedSettingsVersion))
            {
                RebuildField();
                return;
            }
            StepStreaming(maxSpawnsPerFrame);
        }

        public override void DespawnAll()
        {
            base.DespawnAll();
            idOf.Clear();
            homeChunkOf.Clear();
            spawnedByChunk.Clear();
            loadQueue.Clear();
            queuedChunks.Clear();
            chunkSpecBuffer.Clear();
            hasInProgressChunk = false;
            streamer?.Reset();
            Model?.Overlay.Clear();
        }

        // ── Streaming ────────────────────────────────────────────────────────────

        private void StepStreaming(int spawnBudget)
        {
            var anchor = RelativePlanePos(CurrentAnchorPos());

            toLoadBuffer.Clear();
            toUnloadBuffer.Clear();
            streamer.Update(anchor, toLoadBuffer, toUnloadBuffer);

            foreach (var chunk in toLoadBuffer)
            {
                loadQueue.Enqueue(chunk);
                queuedChunks.Add(chunk);
            }
            foreach (var chunk in toUnloadBuffer) UnloadChunk(chunk);

            ProcessLoadQueue(spawnBudget);
        }

        private void ProcessLoadQueue(int spawnBudget)
        {
            while (spawnBudget > 0 && (hasInProgressChunk || loadQueue.Count > 0))
            {
                if (!hasInProgressChunk)
                {
                    var chunk = loadQueue.Dequeue();
                    if (!queuedChunks.Remove(chunk)) continue; // cancelled by unload while queued
                    chunkSpecBuffer.Clear();
                    Model.GetChunkContents(chunk, chunkSpecBuffer);
                    chunkSpecCursor = 0;
                    inProgressChunk = chunk;
                    hasInProgressChunk = true;
                }

                while (spawnBudget > 0 && chunkSpecCursor < chunkSpecBuffer.Count)
                {
                    SpawnFromSpec(inProgressChunk, chunkSpecBuffer[chunkSpecCursor]);
                    chunkSpecCursor++;
                    spawnBudget--;
                }
                if (chunkSpecCursor >= chunkSpecBuffer.Count) hasInProgressChunk = false;
            }
        }

        private void UnloadChunk(Vector2Int chunk)
        {
            // Not yet spawned: cancel the queued load.
            if (queuedChunks.Remove(chunk)) return;

            // Mid-spawn chunk: drop the remaining specs; spawned ones unload below.
            if (hasInProgressChunk && inProgressChunk == chunk) hasInProgressChunk = false;

            if (!spawnedByChunk.TryGetValue(chunk, out var asteroids)) return;
            foreach (var ast in asteroids)
            {
                if (!ast || !idOf.TryGetValue(ast, out var id)) continue;
                idOf.Remove(ast);
                homeChunkOf.Remove(ast);

                if (id.Authored && TrySnapshotOrRehomeFragment(ast, id, chunk)) continue;
                if (!id.Authored) SnapshotBaselineDamage(ast, id);
                AsteroidSpawner.Despawn(ast);
            }
            asteroids.Clear();
        }

        /// <summary>
        /// A fragment that drifted into a still-loaded chunk stays live (re-homed);
        /// otherwise it is snapshotted at rest into the overlay and despawned.
        /// The wide hysteresis band means this freeze happens out of view.
        /// </summary>
        private bool TrySnapshotOrRehomeFragment(AsteroidController ast, AsteroidId id, Vector2Int unloadingChunk)
        {
            var planePos = RelativePlanePos(ast.transform.position);
            var currentChunk = Model.Layout.CellOf(planePos);
            if (currentChunk != unloadingChunk && streamer.IsLoaded(currentChunk))
            {
                Track(ast, id, currentChunk);
                return true;
            }

            Model.Overlay.WriteAuthored(new AuthoredAsteroid
            {
                Id = id,
                PlanePosition = planePos,
                Rotation = ast.transform.rotation,
                MeshIndex = ast.MeshIndex,
                Mass = ast.Mass,
                Scale = ast.transform.localScale.x,
                HealthFraction = HealthFractionOf(ast)
            });
            return false;
        }

        private void SnapshotBaselineDamage(AsteroidController ast, AsteroidId id)
        {
            Model.Overlay.RecordDamage(id, HealthFractionOf(ast));
        }

        // ── Spawning & bookkeeping ───────────────────────────────────────────────

        private void SpawnFromSpec(Vector2Int chunk, in FieldAsteroidSpec spec)
        {
            var spawnSettings = AsteroidSpawner.Settings;
            var meshIndex = Mathf.Clamp(spec.MeshIndex, 0, spawnSettings.meshInfos.Length - 1);
            var attrs = new AsteroidAttributes(
                spawnSettings.meshInfos[meshIndex],
                meshIndex,
                spec.Mass,
                spec.Scale,
                GamePlane.PlaneDirToWorld(spec.PlaneVelocity),
                spec.AngularVelocity);

            var pose = new Pose(ToWorld(spec.PlanePosition), spec.Rotation);
            var ast = AsteroidSpawner.Spawn(pose, attrs, Model.Layout.BreakSeedFor(spec.Id));
            if (spec.HealthFraction < 1f) ast.Damage?.ApplyHealthFraction(spec.HealthFraction);

            Track(ast, spec.Id, chunk);
            HookDestruction(ast);
        }

        private void HandleFragmentSpawned(AsteroidController ast)
        {
            if (!initialized) return;
            var id = Model.NextAuthoredId();
            var chunk = Model.Layout.CellOf(RelativePlanePos(ast.transform.position));
            if (!streamer.IsLoaded(chunk))
            {
                // Born outside the loaded set (shouldn't happen in practice):
                // persist immediately rather than leaking an untracked live object.
                idOf[ast] = id;
                homeChunkOf[ast] = chunk;
                TrySnapshotOrRehomeFragment(ast, id, chunk);
                idOf.Remove(ast);
                homeChunkOf.Remove(ast);
                AsteroidSpawner.Despawn(ast);
                return;
            }
            Track(ast, id, chunk);
            HookDestruction(ast);
        }

        private void Track(AsteroidController ast, AsteroidId id, Vector2Int chunk)
        {
            idOf[ast] = id;
            homeChunkOf[ast] = chunk;
            if (!spawnedByChunk.TryGetValue(chunk, out var list))
                spawnedByChunk[chunk] = list = new List<AsteroidController>();
            list.Add(ast);
            // High-water mark of live radii; pads the obstacle query so a big rock whose
            // center sits just outside the box is still reported. Never shrinks — a
            // conservative pad only costs a slightly wider sweep.
            if (ast.Radius > maxTrackedRadius) maxTrackedRadius = ast.Radius;
        }

        private void Untrack(AsteroidController ast)
        {
            if (!homeChunkOf.TryGetValue(ast, out var chunk)) return;
            idOf.Remove(ast);
            homeChunkOf.Remove(ast);
            if (spawnedByChunk.TryGetValue(chunk, out var list)) list.Remove(ast);
        }

        private void HookDestruction(AsteroidController ast)
        {
            if (!destructionHooked.Add(ast)) return;
            ast.OnDestroyed += _ => HandleAsteroidDestroyed(ast);
        }

        /// <summary>
        /// Destruction persists its outcome: baseline asteroids tombstone their
        /// ID (fragments arrive separately via <see cref="HandleFragmentSpawned"/>);
        /// destroyed fragments simply leave the overlay.
        /// </summary>
        private void HandleAsteroidDestroyed(AsteroidController ast)
        {
            if (!idOf.TryGetValue(ast, out var id)) return;
            if (id.Authored) Model.Overlay.RemoveAuthored(id);
            else Model.Overlay.Tombstone(id);
            Untrack(ast);
        }

        // ── Obstacle field query (B2) ────────────────────────────────────────────

        // High-water mark of live asteroid radii, used to pad the query sweep (see Track).
        private float maxTrackedRadius;
        // Reused gather buffer: all in-range asteroids, before the nearest-N cull. Grows as
        // needed, never shrinks; no per-query allocation once warm.
        private readonly List<AI.Scanning.DetectedObstacle> queryScratch = new(128);
        private readonly List<FieldAsteroidSpec> clearanceSpecScratch = new();

        /// <summary>
        /// Fills <paramref name="buffer"/> with the live asteroids nearest to
        /// <paramref name="centerPlane"/> that OVERLAP a fixed-size AABB (half-extent per axis)
        /// around it — an asteroid whose center lies outside the box but whose radius protrudes
        /// into it is still reported (the scan and the terminal field consume this as collision
        /// geometry, so a center-only cull would blind avoidance to boundary rocks). When more
        /// asteroids overlap the box than <paramref name="buffer"/> can hold, the NEAREST are
        /// kept (see <see cref="AI.Scanning.ObstacleSelection"/>) — not an arbitrary
        /// chunk-scan-order prefix, which in a dense field silently drops near rocks in favour
        /// of far ones. Only spawned, non-destroyed asteroids in the loaded chunks are
        /// reported. The chunk sweep uses the layout cell grid padded by the largest live
        /// radius, then a precise radius-inflated box test rejects corner slop. Fixed obstacles
        /// (<see cref="SetFixedObstacles"/>) overlapping the box compete in the same selection.
        /// </summary>
        public int QueryObstacles(Vector2 centerPlane, float halfExtent, AI.Scanning.DetectedObstacle[] buffer)
        {
            if (buffer == null || buffer.Length == 0) return 0;
            queryScratch.Clear();
            for (var s = 0; s < fixedObstacleSources.Count; s++)
            {
                var source = fixedObstacleSources[s];
                for (var i = 0; i < source.Count; i++)
                {
                    var obstacle = source[i];
                    var reach = halfExtent + obstacle.radius;
                    if (Mathf.Abs(obstacle.position.x - centerPlane.x) > reach
                        || Mathf.Abs(obstacle.position.y - centerPlane.y) > reach) continue;
                    queryScratch.Add(obstacle);
                }
            }
            if (initialized) GatherLiveRocks(centerPlane, halfExtent);
            return AI.Scanning.ObstacleSelection.KeepNearest(queryScratch, centerPlane, buffer);
        }

        private void GatherLiveRocks(Vector2 centerPlane, float halfExtent)
        {
            var relCenter = centerPlane - fieldOriginPlane;
            var sweep = halfExtent + maxTrackedRadius;
            var cellMin = Model.Layout.CellOf(relCenter - new Vector2(sweep, sweep));
            var cellMax = Model.Layout.CellOf(relCenter + new Vector2(sweep, sweep));
            for (var cx = cellMin.x; cx <= cellMax.x; cx++)
            for (var cy = cellMin.y; cy <= cellMax.y; cy++)
            {
                if (!spawnedByChunk.TryGetValue(new Vector2Int(cx, cy), out var list)) continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var ast = list[i];
                    if (!ast) continue;
                    var p = GamePlane.WorldPointToPlane(ast.transform.position);
                    var reach = halfExtent + ast.Radius;
                    if (Mathf.Abs(p.x - centerPlane.x) > reach || Mathf.Abs(p.y - centerPlane.y) > reach) continue;
                    queryScratch.Add(BuildObstacle(ast));
                }
            }
        }

        public bool AnyObstacleWithin(Vector2 centerPlane, float radius)
        {
            for (var s = 0; s < fixedObstacleSources.Count; s++)
            {
                var source = fixedObstacleSources[s];
                for (var i = 0; i < source.Count; i++)
                {
                    var obstacle = source[i];
                    var reach = radius + obstacle.radius;
                    if ((obstacle.position - centerPlane).sqrMagnitude < reach * reach) return true;
                }
            }
            if (!initialized) return false;
            // Rocks drift off the home chunk, so this scans the live set.
            foreach (var ast in homeChunkOf.Keys)
            {
                if (!ast) continue;
                var delta = GamePlane.WorldPointToPlane(ast.transform.position) - centerPlane;
                var reach = radius + ast.Radius;
                if (delta.sqrMagnitude < reach * reach) return true;
            }
            return AnyUnspawnedSpecWithin(centerPlane - fieldOriginPlane, radius);
        }

        // Spawned rocks are left to the live scan; a spawned rock's spec position goes stale once it drifts.
        private bool AnyUnspawnedSpecWithin(Vector2 relCenter, float radius)
        {
            var spawnSettings = AsteroidSpawner.Settings;
            var sweep = radius + spawnSettings.MaxSpawnRadius;
            var cellMin = Model.Layout.CellOf(relCenter - new Vector2(sweep, sweep));
            var cellMax = Model.Layout.CellOf(relCenter + new Vector2(sweep, sweep));
            for (var cx = cellMin.x; cx <= cellMax.x; cx++)
            for (var cy = cellMin.y; cy <= cellMax.y; cy++)
            {
                var chunk = new Vector2Int(cx, cy);
                if (hasInProgressChunk && chunk == inProgressChunk)
                {
                    if (AnySpecWithin(chunkSpecBuffer, chunkSpecCursor, relCenter, radius, spawnSettings.meshInfos)) return true;
                    continue;
                }
                if (streamer.IsLoaded(chunk) && !queuedChunks.Contains(chunk)) continue;
                clearanceSpecScratch.Clear();
                Model.GetChunkContents(chunk, clearanceSpecScratch);
                if (AnySpecWithin(clearanceSpecScratch, 0, relCenter, radius, spawnSettings.meshInfos)) return true;
            }
            return false;
        }

        private static bool AnySpecWithin(List<FieldAsteroidSpec> specs, int from, Vector2 relCenter, float radius,
            AsteroidSpawnSettings.MeshInfo[] meshInfos)
        {
            for (var i = from; i < specs.Count; i++)
            {
                var spec = specs[i];
                var reach = radius + AsteroidGeometry.RadiusFromVolume(meshInfos[spec.MeshIndex].cachedVolume) * spec.Scale;
                if ((spec.PlanePosition - relCenter).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }

        /// <summary>
        /// Projects an asteroid's baked mesh-local lobes to the plane (unconditionally — cheap;
        /// the MPC kill switch, not the field, decides whether to consume them). The primary
        /// circle stays the volume-derived <see cref="AsteroidController.Radius"/>, so selection
        /// and the single-sphere fallback never depend on the bake.
        /// </summary>
        private static AI.Scanning.DetectedObstacle BuildObstacle(AsteroidController ast)
        {
            var velocity = GamePlane.WorldDirToPlane(ast.Rb.linearVelocity);
            var healthPct = HealthFractionOf(ast);
            var lobes = ast.Lobes;
            if (lobes == null)
                return new AI.Scanning.DetectedObstacle(ast.transform.position, ast.Radius, null, velocity, healthPct, ast);

            var n = Mathf.Min(lobes.Length, 3);
            var t = ast.transform;
            var scale = t.lossyScale.x;
            var c0 = ProjectLobe(t, lobes[0], scale);
            var c1 = n > 1 ? ProjectLobe(t, lobes[1], scale) : default;
            var c2 = n > 2 ? ProjectLobe(t, lobes[2], scale) : default;
            return new AI.Scanning.DetectedObstacle(t.position, ast.Radius, null, c0, c1, c2, n, velocity, healthPct, ast);
        }

        private static AI.Scanning.DetectedObstacle.PlaneCircle ProjectLobe(
            Transform t, AsteroidSpawnSettings.MeshInfo.LobeSphere lobe, float scale)
        {
            var world = t.TransformPoint(lobe.center);
            return new AI.Scanning.DetectedObstacle.PlaneCircle(
                GamePlane.WorldPointToPlane(world), lobe.radius * scale);
        }

        // ── Coordinate mapping ───────────────────────────────────────────────────

        private Vector2 RelativePlanePos(Vector3 world) =>
            GamePlane.WorldPointToPlane(world) - fieldOriginPlane;

        private Vector3 ToWorld(Vector2 relativePlanePos) =>
            GamePlane.PlanePointToWorld(relativePlanePos + fieldOriginPlane);

        private static float HealthFractionOf(AsteroidController ast)
        {
            var damage = ast.Damage;
            if (!damage || damage.MaxHealth <= 0f) return 1f;
            return Mathf.Clamp01(damage.Health / damage.MaxHealth);
        }
    }
}
