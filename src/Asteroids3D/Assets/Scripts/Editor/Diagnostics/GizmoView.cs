using System;
using System.Collections.Generic;
using Ships;
using UnityEditor;
using UnityEngine;

namespace Diagnostics
{
    internal enum GizmoScope { All, Selected, Team }

    /// <summary>
    /// Editor-only registry and read seam for the Gizmo View window. Drawers self-register their
    /// subviews (one row each) from an <c>[InitializeOnLoad]</c> static ctor, then at draw time gate
    /// on <see cref="IsOn"/> + <see cref="InScope"/> instead of <c>GizmoType.Selected</c>. Per-subview
    /// on/off flags and the global scope live in EditorPrefs under the "GizmoView." namespace, so they
    /// stay per-dev and out of git. The window is the only writer; drawers only read. One exception is
    /// unscoped: the global Colliders toggle proxies Unity's built-in collider gizmos via GizmoUtility.
    /// </summary>
    [InitializeOnLoad]
    internal static class GizmoView
    {
        internal readonly struct Subview
        {
            public Subview(Type componentType, string key, string displayName, string appearance, string category, bool defaultOn)
            {
                ComponentType = componentType;
                Key = key;
                DisplayName = displayName;
                Appearance = appearance;
                Category = category;
                DefaultOn = defaultOn;
            }

            public Type ComponentType { get; }
            public string Key { get; }
            public string DisplayName { get; }
            public string Appearance { get; }
            public string Category { get; }
            public bool DefaultOn { get; }
        }

        private const string ScopePref = "GizmoView.Scope";
        private const string ScopeTeamPref = "GizmoView.ScopeTeam";
        private const string CollidersPref = "GizmoView.Colliders";

        private static readonly Type[] ColliderTypes =
        {
            typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider),
        };

        private static readonly List<Subview> Registered = new();

        internal static IReadOnlyList<Subview> Subviews => Registered;

        // Unity's collider gizmo state dies with each domain reload; delayCall waits until it can be set.
        static GizmoView() => EditorApplication.delayCall += () => ApplyColliders(CollidersOn);

        internal static void Register(Type componentType, string key, string displayName, string appearance,
            string category, bool defaultOn = false) =>
            Registered.Add(new Subview(componentType, key, displayName, appearance, category, defaultOn));

        internal static bool IsOn(Type componentType, string key) =>
            EditorPrefs.GetBool(PrefKey(componentType, key), DefaultOn(componentType, key));

        internal static void SetOn(Type componentType, string key, bool on) => EditorPrefs.SetBool(PrefKey(componentType, key), on);

        internal static GizmoScope Scope
        {
            get => (GizmoScope)EditorPrefs.GetInt(ScopePref, (int)GizmoScope.All);
            set => EditorPrefs.SetInt(ScopePref, (int)value);
        }

        internal static int ScopeTeam
        {
            get => EditorPrefs.GetInt(ScopeTeamPref, 0);
            set => EditorPrefs.SetInt(ScopeTeamPref, value);
        }

        // The player's ship always reads team 0, so "Team 0" covers the player and team-0 AI.
        internal static bool InScope(Component component)
        {
            switch (Scope)
            {
                case GizmoScope.All:
                    return true;
                case GizmoScope.Selected:
                    var selectedShip = component.GetComponentInParent<Ship>();
                    return Selection.Contains(component.gameObject) || (selectedShip && Selection.Contains(selectedShip.gameObject));
                case GizmoScope.Team:
                    var teamShip = component.GetComponentInParent<Ship>();
                    return teamShip && teamShip.teamNumber == ScopeTeam;
                default:
                    return false;
            }
        }

        internal static int ScopeCount()
        {
            var ships = UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None);
            if (Scope == GizmoScope.All) return ships.Length;

            var count = 0;
            foreach (var ship in ships)
                if (InScope(ship)) count++;
            return count;
        }

        internal static bool CollidersOn
        {
            get => EditorPrefs.GetBool(CollidersPref, false);
            set
            {
                EditorPrefs.SetBool(CollidersPref, value);
                ApplyColliders(value);
            }
        }

        private static void ApplyColliders(bool on)
        {
            foreach (var type in ColliderTypes)
                if (GizmoUtility.TryGetGizmoInfo(type, out _))
                    GizmoUtility.SetGizmoEnabled(type, on, false);
        }

        private static bool DefaultOn(Type componentType, string key)
        {
            foreach (var subview in Registered)
                if (subview.ComponentType == componentType && subview.Key == key) return subview.DefaultOn;
            return false;
        }

        private static string PrefKey(Type componentType, string key) => $"GizmoView.{componentType.Name}.{key}";
    }
}
