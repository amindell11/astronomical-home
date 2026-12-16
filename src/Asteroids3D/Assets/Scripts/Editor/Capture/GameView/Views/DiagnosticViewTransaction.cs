using System;
using System.Linq;
using Diagnostics;
using Capture.GameView.Recovery;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Capture.GameView.Views
{
    internal sealed class DiagnosticViewTransaction
    {
        private readonly UnityGameViewAdapter gameView = new();
        private readonly GizmoInfo[] gizmos;
        private readonly Object[] selection;
        private readonly Object activeSelection;
        private readonly EditorWindow focusedWindow;
        private readonly CaptureRecoveryState recovery;
        private readonly GizmoViewState gizmoView;
        private bool restored;

        public DiagnosticViewTransaction(Type[] profileTypes, Object[] subjects, Object activeSubject,
            GizmoScope scope, int scopeTeam, bool presentation = false)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException(
                    "Native Game View capture needs a graphics device; launch without -nographics.");
            ValidateTypes(profileTypes);

            gizmos = GizmoUtility.GetGizmoInfo();
            selection = Selection.objects;
            activeSelection = Selection.activeObject;
            focusedWindow = EditorWindow.focusedWindow;
            gizmoView = GizmoViewState.Snapshot();
            recovery = CaptureRecoveryJournal.Create(gizmos, gameView.Snapshot(),
                UrpGizmoCaptureAdapter.CompatibilityMode, UrpGizmoCaptureAdapter.GlobalSettingsDirty);
            if (presentation) PresentationSettings.Snapshot(recovery);
            CaptureRecoveryJournal.Write(recovery);

            try
            {
                UrpGizmoCaptureAdapter.Prepare();
                DisableAllAnnotations();
                foreach (var type in profileTypes) GizmoUtility.SetGizmoEnabled(type, true, false);
                DriveGizmoView(profileTypes, scope, scopeTeam);
                SetSelection(subjects, activeSubject);
                gameView.SetGizmos(profileTypes.Length > 0);
            }
            catch
            {
                Restore();
                throw;
            }
        }

        // Presentation-off views use native collider silhouettes.
        private static void DriveGizmoView(Type[] profileTypes, GizmoScope scope, int scopeTeam)
        {
            foreach (var subview in GizmoView.Subviews)
                if (Array.IndexOf(profileTypes, subview.ComponentType) >= 0)
                    GizmoView.SetOn(subview.ComponentType, subview.Key, true);
            GizmoView.Scope = scope;
            if (scope == GizmoScope.Team) GizmoView.ScopeTeam = scopeTeam;
            GizmoView.CollidersOn = profileTypes.Length > 0;
        }

        // activeObject narrows selection, so the full hierarchy must land last.
        public void SetSelection(Object[] subjects, Object activeSubject)
        {
            Selection.activeObject = activeSubject;
            Selection.objects = subjects ?? Array.Empty<Object>();
        }

        public void Restore()
        {
            if (restored) return;
            restored = true;

            CaptureRecoveryJournal.AttemptAll("Native gizmo capture state restoration was incomplete; journal retained.",
                () => Application.runInBackground = recovery.runInBackground,
                // CollidersOn re-drives GizmoUtility; RestoreGizmos must run after to own the native table.
                gizmoView.Restore,
                () => CaptureRecoveryJournal.RestoreGizmos(recovery.gizmos),
                RestoreSelection,
                () => gameView.Restore(recovery.gameView),
                RestoreFocus,
                () => PresentationSettings.Restore(recovery),
                () => UrpGizmoCaptureAdapter.Restore(recovery.renderGraphCompatibilityMode),
                () => UrpGizmoCaptureAdapter.RestoreGlobalSettingsDirtyState(recovery.renderPipelineSettingsDirty));
            CaptureRecoveryJournal.Delete();
        }

        private static void ValidateTypes(Type[] profileTypes)
        {
            if (profileTypes == null)
                throw new ArgumentException("Native gizmo capture resolved a null profile.");
            foreach (var type in profileTypes)
                if (!GizmoUtility.TryGetGizmoInfo(type, out _))
                    throw new InvalidOperationException(
                        $"Native gizmo capture profile declares {type.FullName}, but Unity has no registered gizmo for it.");
        }

        private void DisableAllAnnotations()
        {
            foreach (var saved in gizmos)
            {
                var disabled = saved;
                disabled.gizmoEnabled = false;
                disabled.iconEnabled = false;
                GizmoUtility.ApplyGizmoInfo(disabled, false);
            }
        }

        // Lifetime-aware: a window closed during the capture is destroyed, not null.
        private void RestoreFocus()
        {
            if (focusedWindow) focusedWindow.Focus();
        }

        private void RestoreSelection()
        {
            Selection.activeObject = activeSelection ? activeSelection : null;
            Selection.objects = selection.Where(item => item).ToArray();
        }

        // GizmoView settings persist in machine-wide EditorPrefs.
        private sealed class GizmoViewState
        {
            private readonly (Type type, string key, bool on)[] subviews;
            private readonly GizmoScope scope;
            private readonly int scopeTeam;
            private readonly bool colliders;

            private GizmoViewState((Type, string, bool)[] subviews, GizmoScope scope, int scopeTeam, bool colliders)
            {
                this.subviews = subviews;
                this.scope = scope;
                this.scopeTeam = scopeTeam;
                this.colliders = colliders;
            }

            public static GizmoViewState Snapshot()
            {
                var registered = GizmoView.Subviews;
                var saved = new (Type, string, bool)[registered.Count];
                for (var i = 0; i < registered.Count; i++)
                    saved[i] = (registered[i].ComponentType, registered[i].Key,
                        GizmoView.IsOn(registered[i].ComponentType, registered[i].Key));
                return new GizmoViewState(saved, GizmoView.Scope, GizmoView.ScopeTeam, GizmoView.CollidersOn);
            }

            public void Restore()
            {
                foreach (var (type, key, on) in subviews) GizmoView.SetOn(type, key, on);
                GizmoView.Scope = scope;
                GizmoView.ScopeTeam = scopeTeam;
                GizmoView.CollidersOn = colliders;
            }
        }
    }
}
