using System.Collections.Generic;
using Combat.Tethers;
using Combat.Weapons.Arsenal;
using Game.Runs;

namespace Game.Player.Recorders
{
    public sealed class HarpoonUsage
    {
        private Harpoons weapon;
        private HarpoonRow tally;
        private bool equipped;
        private bool running;

        public void Bind(Harpoons mount)
        {
            if (weapon)
            {
                weapon.OnFire -= Fired;
                weapon.Hooked -= Hooked;
                weapon.YankCompleted -= Yanked;
                weapon.PinFormed -= Pinned;
            }

            weapon = mount;
            if (!weapon) return;
            equipped = true;
            weapon.OnFire += Fired;
            weapon.Hooked += Hooked;
            weapon.YankCompleted += Yanked;
            weapon.PinFormed += Pinned;
        }

        public void Reset()
        {
            tally = default;
            equipped = false;
            running = false;
        }

        public void Begin() => running = true;
        public void End() => running = false;

        public IReadOnlyList<HarpoonRow> Rows() =>
            equipped ? new[] { tally } : System.Array.Empty<HarpoonRow>();

        private void Fired()
        {
            if (running) tally.shots++;
        }

        private void Hooked(HookTarget target)
        {
            if (!running) return;
            if (target.IsAsteroid) tally.rockHooks++;
            else tally.shipHooks++;
        }

        private void Yanked()
        {
            if (running) tally.yanks++;
        }

        private void Pinned()
        {
            if (running) tally.pins++;
        }
    }
}
