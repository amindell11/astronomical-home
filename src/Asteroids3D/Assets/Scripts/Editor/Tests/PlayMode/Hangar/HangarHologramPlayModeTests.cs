#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Game;
using NUnit.Framework;
using Ships;
using Ships.Presentation;
using Ships.Visuals;
using UI.Hangar;
using UI.Hangar.Hardware;
using UI.Hangar.Hologram;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Hangar
{
    [Category("UI")]
    public sealed class HangarHologramPlayModeTests
    {
        private const string ProfilePath = "Assets/Settings/UI/HangarHologram.asset";
        private const string GameHostPath = "Assets/Prefabs/Game/GameHost.prefab";
        private const string ConsolePath = "Assets/Prefabs/UI/HangarConsole.prefab";
        private const float EntrySeconds = 1.8f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private HangarHologramProfile profile;
        private HangarPreviewStage stage;
        private GameObject instance;

        [SetUp]
        public void SetUp() => profile = AssetDatabase.LoadAssetAtPath<HangarHologramProfile>(ProfilePath);

        [TearDown]
        public void TearDown()
        {
            if (stage) Object.DestroyImmediate(stage.gameObject);
            if (instance) Object.Destroy(instance);
        }

        [Test]
        public void EveryOfferedShip_WearsTheHologram_AcrossSwitchesAndPoolReuse()
        {
            var ships = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPath).hangarOffer.ships;
            stage = HangarPreviewStage.Create(null, new Vector2Int(256, 256), new Rect(0f, 0f, 1f, 1f), ships,
                profile.Restyle);
            // Hosted runs have no GPU to render with.
            stage.GetComponentInChildren<Camera>().enabled = false;
            stage.Show(ships[0], backwards: false);
            Settle(ships[0]);

            // A lap shows every ship and reuses the first; one step back reuses the last.
            var index = 0;
            foreach (var step in Enumerable.Repeat(1, ships.Length).Append(-1))
            {
                index = (index + step + ships.Length) % ships.Length;
                stage.Show(ships[index], backwards: step < 0);
                Settle(ships[index]);
            }

            var copies = stage.GetComponentsInChildren<HangarPreviewFlight>(true);
            Assert.That(copies.Select(copy => copy.name), Is.EquivalentTo(ships.Select(ship => ship.name + "_Preview")));
            var wide = new MaterialPropertyBlock();
            var slot = new MaterialPropertyBlock();
            var carried = 0;
            foreach (var copy in copies)
            {
                var template = ships.Single(ship => copy.name == ship.name + "_Preview").VisualRig.Silhouette;
                Assert.That(copy.GetComponentsInChildren<HullVisuals>(true), Is.Not.Empty, $"{copy.name} keeps its HullVisuals");
                var silhouette = copy.GetComponent<ShipVisualRig>().Silhouette;
                for (var s = 0; s < silhouette.Count; s++)
                {
                    var r = silhouette[s];
                    var own = template[s].sharedMaterials;
                    var worn = r.sharedMaterials;
                    r.GetPropertyBlock(wide);
                    for (var i = 0; i < worn.Length; i++)
                    {
                        var where = $"{copy.name}/{r.name} slot {i}";
                        var counterpart = profile.Restyle.CounterpartOf(own[i]);
                        Assert.That(worn[i], Is.SameAs(counterpart ? counterpart : own[i]), where);
                        if (!counterpart) continue;
                        r.GetPropertyBlock(slot, i);
                        carried += AssertCarried(own[i], counterpart.shader, slot, where);
                        if (wide.HasColor(BaseColorId) && slot.HasColor(BaseColorId))
                            AssertColor(wide.GetColor(BaseColorId), slot.GetColor(BaseColorId), $"{where} renderer-wide _BaseColor");
                    }
                }
            }
            Assert.That(carried, Is.GreaterThan(0), "some ship values reach the hologram");
        }

        [UnityTest, Category("RequiresGraphics")]
        public IEnumerator Surface_ShowsASeeThroughShip_BeforeAndAfterAShipStep()
        {
            var console = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(ConsolePath));
            instance = console.gameObject;
            console.transform.position = new Vector3(0f, -2000f, 0f);
            var ships = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPath).hangarOffer.ships;
            var projector = console.Projector;
            projector.Open(ships, ships[0]);
            yield return new WaitForSeconds(EntrySeconds);
            AssertShowsASeeThroughShip(projector);

            projector.Select(ships[1], 1);
            yield return new WaitForSeconds(EntrySeconds);
            AssertShowsASeeThroughShip(projector);
        }

        private static void AssertShowsASeeThroughShip(HangarHologramProjector projector)
        {
            Assert.That(Alphas(projector.Stage.Texture).Any(alpha => alpha > .3f && alpha < .95f), Is.True, "the hull is see-through");
            var block = new MaterialPropertyBlock();
            var shown = projector.GetComponentsInChildren<MeshRenderer>().Select(renderer =>
            {
                renderer.GetPropertyBlock(block);
                return block.GetTexture(MainTexId) as RenderTexture;
            }).First(texture => texture);
            var alphas = Alphas(shown);
            Assert.That(alphas.Max(), Is.GreaterThan(.5f), "the surface shows a ship");
            Assert.That(alphas.Min(), Is.LessThan(.05f), "the bay shows around it");
        }

        private static float[] Alphas(RenderTexture texture)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var read = new Texture2D(texture.width, texture.height, TextureFormat.RGBAFloat, false, true);
            try
            {
                read.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                read.Apply();
                return read.GetPixels().Select(pixel => pixel.a).ToArray();
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(read);
            }
        }

        private void Settle(Ship ship)
        {
            for (var elapsed = 0f; elapsed < 3f; elapsed += .02f)
            {
                stage.Step(.02f);
                var active = stage.GetComponentsInChildren<HangarPreviewFlight>();
                if (active.Length == 1 && active[0].name == ship.name + "_Preview") return;
            }
            Assert.Fail($"{ship.name}'s handoff never settled");
        }

        private static int AssertCarried(Material own, Shader counterpart, MaterialPropertyBlock block, string where)
        {
            var carried = 0;
            var tagged = Enumerable.Range(0, counterpart.GetPropertyCount())
                .Where(i => (counterpart.GetPropertyFlags(i) & ShaderPropertyFlags.PerRendererData) != 0).ToArray();
            foreach (var i in tagged)
            {
                var id = counterpart.GetPropertyNameId(i);
                if (!own.HasProperty(id)) continue;
                var property = $"{where} {counterpart.GetPropertyName(i)}";
                switch (counterpart.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color:
                        AssertColor(block.GetColor(id), own.GetColor(id), property);
                        break;
                    case ShaderPropertyType.Vector:
                        Assert.That(block.GetVector(id), Is.EqualTo(own.GetVector(id)), property);
                        break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range:
                        Assert.That(block.GetFloat(id), Is.EqualTo(own.GetFloat(id)), property);
                        break;
                    case ShaderPropertyType.Int:
                        Assert.That(block.GetInteger(id), Is.EqualTo(own.GetInteger(id)), property);
                        break;
                    case ShaderPropertyType.Texture:
                        var texture = own.GetTexture(id);
                        if (!texture)
                        {
                            Assert.IsFalse(block.HasTexture(id), $"{property} keeps the counterpart's own texture");
                            continue;
                        }
                        Assert.That(block.GetTexture(id), Is.SameAs(texture), property);
                        if ((counterpart.GetPropertyFlags(i) & ShaderPropertyFlags.NoScaleOffset) == 0)
                        {
                            var scale = own.GetTextureScale(id);
                            var offset = own.GetTextureOffset(id);
                            Assert.That(block.GetVector(counterpart.GetPropertyName(i) + "_ST"),
                                Is.EqualTo(new Vector4(scale.x, scale.y, offset.x, offset.y)), property + "_ST");
                        }
                        break;
                }
                carried++;
            }
            return carried;
        }

        // A block's color round-trips through linear space.
        private static void AssertColor(Color actual, Color expected, string what) =>
            Assert.That(Vector4.Distance(actual, expected), Is.LessThan(1e-4f), $"{what}: {actual} vs {expected}");
    }
}
#endif
