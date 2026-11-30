using AI;

namespace Tests.Common
{
    public sealed class TestableFlight : AIFlight
    {
        public void CallAwake() => Awake();
        public void Step() => FixedUpdate();
    }
}
