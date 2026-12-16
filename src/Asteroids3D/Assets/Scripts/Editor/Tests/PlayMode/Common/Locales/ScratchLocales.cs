#if UNITY_EDITOR
using Substrate.Services.Locales;
using UnityEngine;

namespace Tests.PlayMode.Common.Locales
{
    /// <summary>Locale templates that cost a fixture without a GPU little to show.</summary>
    public static class ScratchLocales
    {
        /// <summary>
        /// A copy of the locale prefab without its cloud banks, whose tiles take seconds to bake on a CPU.
        /// It sleeps under <paramref name="templates"/>, made inactive on first use; the fixture destroys it.
        /// </summary>
        public static LocaleSky WithoutCloudBanks(string prefabPath, ref GameObject templates)
        {
            if (!templates)
            {
                templates = new GameObject("Locale templates");
                templates.SetActive(false);
            }
            var prefab = TestAssets.Load<LocaleSky>(prefabPath);
            var copy = Object.Instantiate(prefab, templates.transform);
            copy.name = prefab.name;
            foreach (var bank in copy.GetComponentsInChildren<CloudBankTile>(true)) Object.DestroyImmediate(bank);
            return copy;
        }
    }
}
#endif
