using System;
using System.Collections.Generic;
using Combat.Weapons;
using Ships;
using Substrate;
using UI.Placement;
using UI.Projection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.PlayerState
{
    /// <summary>
    /// The weapon badge: the HUD icon of each weapon an enemy carries, pinned under the ship so the player reads its
    /// threat before engaging. Only priority threats wear one: a ship with a shield (rivals, elites) or an ordnance
    /// (specialist minions); shieldless gun minions stay bare. Unlike the status bars it shows whenever the ship is on
    /// screen and unconcealed, muted until the player targets it.
    /// </summary>
    public sealed class WeaponBadge : MonoBehaviour
    {
        private const float IconSize = 34f;
        private const float IconGap = 6f;
        private const float BelowHull = 20f;
        internal const float RestAlpha = .55f;
        private const float BrightenSeconds = .15f;

        private Ship ship;
        private Camera worldCamera;
        private Canvas canvas;
        private Transform iconRoot;
        private RectTransform rect;
        private CanvasGroup visibility;
        private IReadOnlyList<Renderer> silhouette;
        private readonly List<Image> icons = new();
        private WeaponComponent shownPrimary;
        private WeaponComponent shownSecondary;
        private bool targeted;
        private float brightness = RestAlpha;

        internal IReadOnlyList<Image> Icons => icons;
        internal float Alpha => visibility.alpha;

        public static WeaponBadge Create(Canvas canvas, Camera worldCamera, Ship ship,
            CanopyProjection projection = null, Func<bool> isVisible = null)
        {
            var root = new GameObject("Weapon badge", typeof(RectTransform), typeof(CanvasGroup));
            root.SetActive(false);
            root.layer = canvas.gameObject.layer;
            root.transform.SetParent(canvas.transform, false);
            var badge = root.AddComponent<WeaponBadge>();
            badge.ship = ship;
            badge.worldCamera = worldCamera;
            badge.canvas = canvas;
            badge.iconRoot = InstrumentAppear.Create(root.transform, projection,
                () => badge.visibility.alpha > 0f && (isVisible?.Invoke() ?? true)).transform;
            root.SetActive(true);
            return badge;
        }

        internal static bool Wears(Ship ship) =>
            !ship.CompareTag(TagNames.Player)
            && (ship.Damage.Shield.MaxValue > 0f || (ship.Weapons && ship.Weapons.Secondary));

        public void Present(bool targeted) => this.targeted = targeted;

        private void Awake()
        {
            rect = GetComponent<RectTransform>();
            visibility = GetComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            silhouette = ship.VisualRig && ship.VisualRig.Silhouette.Count > 0
                ? ship.VisualRig.Silhouette
                : ship.GetComponentsInChildren<MeshRenderer>(true);
        }

        private void LateUpdate()
        {
            RefreshIcons();
            var point = worldCamera.WorldToScreenPoint(ship.transform.position);
            var visible = icons.Count > 0 && Wears(ship) && ship.gameObject.activeInHierarchy
                && (!ship.VisualRig || ship.VisualRig.gameObject.activeInHierarchy)
                && !ship.Lock.IsConcealed && point.z >= 0f && worldCamera.pixelRect.Contains(point);
            if (!visible)
            {
                visibility.alpha = 0f;
                brightness = RestAlpha;
                return;
            }

            brightness = Mathf.MoveTowards(brightness, targeted ? 1f : RestAlpha, Time.deltaTime / BrightenSeconds);
            visibility.alpha = brightness;
            var bottom = point.y;
            foreach (var renderer in silhouette)
            {
                var bounds = renderer.bounds;
                bottom = Mathf.Min(bottom, worldCamera.WorldToScreenPoint(
                    new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)).y);
            }
            point.y = bottom - BelowHull * canvas.scaleFactor;
            ScreenPin.Place(rect, canvas, point);
            rect.localScale = Vector3.one * Mathf.Clamp(17f / worldCamera.orthographicSize, .8f, 1.15f);
        }

        private void RefreshIcons()
        {
            var weapons = ship.Weapons;
            var primary = weapons ? weapons.Primary : null;
            var secondary = weapons ? weapons.Secondary : null;
            if (primary == shownPrimary && secondary == shownSecondary) return;

            shownPrimary = primary;
            shownSecondary = secondary;
            foreach (var icon in icons) Destroy(icon.gameObject);
            icons.Clear();
            AddIcon(primary);
            AddIcon(secondary);
            for (var i = 0; i < icons.Count; i++)
                icons[i].rectTransform.anchoredPosition =
                    new Vector2((i - (icons.Count - 1) * .5f) * (IconSize + IconGap), 0f);
        }

        private void AddIcon(WeaponComponent weapon)
        {
            if (!weapon) return;
            var go = new GameObject(weapon.name, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(iconRoot, false);
            var image = go.GetComponent<Image>();
            image.sprite = weapon.HudIcon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = Vector2.one * IconSize;
            icons.Add(image);
        }
    }
}
