using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.UI.PlayerState
{
    [Category("UI")]
    public sealed class ShieldRingCanvasEditModeTests
    {
        [Test]
        public void ShieldCanvasAndRingRenderWithTheWorld()
        {
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Visuals/Ships/_Shared/ShipBaseRig.prefab");
            var shield = rig.transform.Find("Shield");
            Assert.That(shield.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
            var main = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cameras/Main Camera.prefab")
                .GetComponent<Camera>();
            var ui = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cameras/UI Cam.prefab")
                .GetComponent<Camera>();
            foreach (var child in shield.GetComponentsInChildren<Transform>(true))
            {
                var mask = 1 << child.gameObject.layer;
                Assert.That(main.cullingMask & mask, Is.Not.Zero, child.name);
                Assert.That(ui.cullingMask & mask, Is.Zero, child.name);
            }
        }
    }
}
