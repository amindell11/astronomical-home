using System;
using System.Collections.Generic;
using Game.Player;
using Ships;
using Ships.Presentation;
using Substrate;
using UnityEngine;
using UnityEngine.UI;
using Utils;
using UI.PlayerState.Alerts;
using UI.Popups;
using UI.Projection;
using UI.Weapons;

namespace UI.PlayerState
{
    /// <summary>
    /// Session-owned ship indicators and lock reticles share a recap fade independently of the main HUD.
    /// Each frame it picks the player's one target (the missile lock, else the enemy nearest the cursor)
    /// and tells each indicator whether it is targeted. It also pins a weapon badge under each priority enemy.
    /// It pops the words raised on the player's ship, and the hull gain, over the world.
    /// The player's own reticle is bound as the threat
    /// reticle, rebound whenever the player ship changes, and the edge arcs warn of off-screen threats to it.
    /// </summary>
    public sealed class ShipStatusOverlay : MonoBehaviour
    {
        private readonly Dictionary<Ship, ShipStatusIndicator> indicators = new();
        private readonly Dictionary<Ship, WeaponBadge> badges = new();
        private readonly Dictionary<Ship, (InstrumentAppear appearance, LockOnIndicator reticle)> reticles = new();
        private readonly Dictionary<Ship, Action<Word, Vector3>> words = new();
        private SubscribedSet<Ship> ships;
        private Camera worldCamera;
        private Canvas canvas;
        private CanvasGroup visibility;
        private CanvasGroup worldVisibility;
        private LockOnIndicator reticlePrefab;
        private CanopyProjection projection;
        private PlayerControls controls;
        private Font font;
        private Material textMaterial;
        private ThreatEdgeArcs edgeArcs;
        private Ship threatened;

        public static ShipStatusOverlay Create(Canvas hud, SubscribedSet<Ship> ships, Camera worldCamera,
            LockOnIndicator reticlePrefab, CanopyProjection projection, Font font, Material textMaterial)
        {
            if (!reticlePrefab) throw new ArgumentNullException(nameof(reticlePrefab));
            if (!projection) throw new ArgumentNullException(nameof(projection));
            var root = new GameObject("Ship status overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            root.layer = hud.gameObject.layer;
            root.transform.SetParent(hud.transform.parent, false);
            var overlay = root.AddComponent<ShipStatusOverlay>();
            overlay.canvas.renderMode = RenderMode.ScreenSpaceCamera;
            overlay.canvas.worldCamera = hud.worldCamera;
            overlay.canvas.planeDistance = hud.worldCamera.nearClipPlane + .1f;
            overlay.canvas.sortingOrder = hud.sortingOrder - 1;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            overlay.worldCamera = worldCamera;
            overlay.reticlePrefab = reticlePrefab;
            overlay.projection = projection;
            overlay.font = font;
            overlay.textMaterial = textMaterial;
            overlay.worldVisibility = new GameObject("Ship lock overlay").AddComponent<CanvasGroup>();
            overlay.worldVisibility.gameObject.layer = hud.gameObject.layer;
            overlay.ships = ships;
            overlay.edgeArcs = ThreatEdgeArcs.Create(root.transform, worldCamera, ships);
            ships.OnAdd += overlay.Add;
            ships.OnRemove += overlay.Remove;
            foreach (var ship in ships) overlay.Add(ship);
            return overlay;
        }

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            visibility = GetComponent<CanvasGroup>();
            controls = new PlayerControls();
        }

        private void OnEnable() => controls.Flight.AimPoint.Enable();

        private void OnDisable() => controls.Flight.AimPoint.Disable();

        private void Update()
        {
            var profile = projection.Profile;
            var aim = controls.Flight.AimPoint.ReadValue<Vector2>();
            var reach = profile.targetPickRadius * Screen.height;
            var nearest = reach * reach;
            Ship player = null;
            Ship pointed = null;
            foreach (var ship in indicators.Keys)
            {
                if (ship.CompareTag(TagNames.Player))
                {
                    player = ship;
                    continue;
                }
                if (!ship.gameObject.activeInHierarchy || ship.Lock.IsConcealed) continue;
                var point = worldCamera.WorldToScreenPoint(ship.transform.position);
                var distance = ((Vector2)point - aim).sqrMagnitude;
                if (point.z < 0f || distance > nearest) continue;
                nearest = distance;
                pointed = ship;
            }
            var sensor = player ? player.Targeting : null;
            var locked = sensor ? sensor.CurrentTarget as Ship : null;
            var target = locked ? locked : pointed;
            if (player != threatened) BindThreatReticle(player);
            edgeArcs.Present(player);
            foreach (var (ship, indicator) in indicators)
            {
                indicator.Present(player, ship == target, profile);
                badges[ship].Present(ship == target);
            }
        }

        private void BindThreatReticle(Ship player)
        {
            if (threatened && reticles.ContainsKey(threatened)) BindReticle(threatened, threat: false);
            threatened = player;
            if (player) BindReticle(player, threat: true);
        }

        private void BindReticle(Ship ship, bool threat) =>
            reticles[ship].reticle.Initialize(ship.Lock, Pose(ship), threat);

        private static Transform Pose(Ship ship) => ship.VisualRig ? ship.VisualRig.transform : ship.transform;

        public void SetOpacity(float opacity) => visibility.alpha = worldVisibility.alpha = opacity;

        public void ShowHullGain(float amount, Vector3 worldPoint) =>
            ShowWord(new Word($"+{Mathf.Max(1, Mathf.RoundToInt(amount))} HULL", StatusBarUI.HullTint), worldPoint);

        private void ShowWord(Word word, Vector3 worldPoint) =>
            WordPopup.Show(canvas, worldCamera, font, textMaterial, word.Text, word.Color, worldPoint);

        private void Add(Ship ship)
        {
            indicators.Add(ship, ShipStatusIndicator.Create(canvas, worldCamera, ship, projection,
                () => visibility.alpha > 0f));
            badges.Add(ship, WeaponBadge.Create(canvas, worldCamera, ship, projection, () => visibility.alpha > 0f));
            LockOnIndicator reticle = null;
            var appearance = InstrumentAppear.Create(worldVisibility.transform, projection,
                () => worldVisibility.alpha > 0f && reticle.Visible);
            appearance.transform.localScale = Pose(ship).lossyScale;
            reticle = Instantiate(reticlePrefab, appearance.transform);
            reticles.Add(ship, (appearance, reticle));
            BindReticle(ship, threat: false);
            Action<Word, Vector3> pop = (word, at) =>
            {
                if (ship.CompareTag(TagNames.Player)) ShowWord(word, at);
            };
            ship.Words.Raised += pop;
            words.Add(ship, pop);
        }

        private void Remove(Ship ship)
        {
            Destroy(indicators[ship].gameObject);
            indicators.Remove(ship);
            Destroy(badges[ship].gameObject);
            badges.Remove(ship);
            if (reticles.Remove(ship, out var reticle)) Destroy(reticle.appearance.gameObject);
            if (ship == threatened) threatened = null;
            ship.Words.Raised -= words[ship];
            words.Remove(ship);
        }

        private void OnDestroy()
        {
            controls.Dispose();
            if (worldVisibility) Destroy(worldVisibility.gameObject);
            foreach (var (ship, pop) in words) ship.Words.Raised -= pop;
            if (ships == null) return;
            ships.OnAdd -= Add;
            ships.OnRemove -= Remove;
        }
    }
}
