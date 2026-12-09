using System.Collections.Generic;
using UnityEngine;

namespace Substrate.Services.Locales
{
    /// <summary>
    /// Owns retired cloud-bank textures for one locale root. Active layers own their textures;
    /// the cache retains at most three unused textures and evicts the oldest retirement first.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class CloudBankTileCache : MonoBehaviour
    {
        private const int RetiredLimit = 3;
        private readonly List<Entry> retired = new(RetiredLimit);

        private readonly struct Entry
        {
            internal readonly Material Material;
            internal readonly Hash128 State;
            internal readonly RenderTexture Texture;

            internal Entry(Material material, Hash128 state, RenderTexture texture)
            {
                Material = material;
                State = state;
                Texture = texture;
            }
        }

        internal RenderTexture Take(Material material, Hash128 state)
        {
            for (var i = retired.Count - 1; i >= 0; i--)
            {
                var entry = retired[i];
                if (entry.Material != material) continue;
                retired.RemoveAt(i);
                if (entry.State == state && entry.Texture.IsCreated()) return entry.Texture;
                CloudBankTile.DisposeTile(entry.Texture);
            }
            return null;
        }

        internal void Retire(Material material, Hash128 state, RenderTexture texture)
        {
            for (var i = retired.Count - 1; i >= 0; i--)
                if (retired[i].Material == material) Evict(i);
            if (retired.Count == RetiredLimit) Evict(0);
            retired.Add(new Entry(material, state, texture));
        }

        private void OnDisable()
        {
            for (var i = retired.Count - 1; i >= 0; i--) Evict(i);
        }

        private void Evict(int index)
        {
            CloudBankTile.DisposeTile(retired[index].Texture);
            retired.RemoveAt(index);
        }
    }
}
