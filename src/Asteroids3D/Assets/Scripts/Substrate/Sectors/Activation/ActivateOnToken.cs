using System.Collections;
using UnityEngine;
using Substrate.Sectors.Elements;

namespace Substrate.Sectors.Activation
{
    /// <summary>Turns its own GameObject on or off when the named bus token goes true — the actee subscribes; no peer commands it.</summary>
    public class ActivateOnToken : SectorModule
    {
        [SerializeField] private string token;
        [Tooltip("On: the object starts dormant and turns on when the token goes true. Off: the object starts on and turns off when the token goes true.")]
        [SerializeField] private bool activates = true;

        private SectorEventBus bus;

        public void Configure(string token, bool activates = true)
        {
            this.token = token;
            this.activates = activates;
        }

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                Debug.LogError($"ActivateOnToken on '{name}' has a blank token — module is inert.", this);
                yield break;
            }

            bus = ctx.Bus;
            if (bus == null) yield break;
            bus.Changed += OnBusChanged;
            OnBusChanged(token);
        }

        public override IEnumerator Teardown(SectorBuildContext ctx)
        {
            if (bus != null) bus.Changed -= OnBusChanged;
            bus = null;
            gameObject.SetActive(!activates);
            yield break;
        }

        private void OnBusChanged(string changed)
        {
            if (changed == token && bus.Get(token)) gameObject.SetActive(activates);
        }
    }
}
