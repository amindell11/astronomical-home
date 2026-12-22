using Movement;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    /// <summary>
    /// One control tape's rollout, a step at a time: through <see cref="Actuators.StepTransition"/> when the
    /// pilot flies <see cref="Coupled"/>, through <see cref="Model.Step"/> under the live aim servo otherwise.
    /// The solver jobs, the predicted-state replay and the editor cost breakdown all step tapes through it,
    /// so what the solver scores, what the ship publishes and what the inspector shows cannot drift apart.
    /// </summary>
    public struct Rollout
    {
        public State state;
        public Control applied;
        public float Time { get; private set; }
        private readonly bool coupled;
        private readonly bool hasEnemy;
        private readonly CandidateAction action;
        private Actuators.RolloutState actuators;
        private float tetherLength;
        private MissileThreat.RolloutState missile;

        public static bool Coupled(in Config cfg, in ActuatorPack pack) => cfg.wActuatorPayoff > 0f && pack.AnyActive;

        public Rollout(State initial, Control lastControl, in CandidateAction action, in CostInput input, in Config cfg)
        {
            state = initial;
            applied = lastControl;
            Time = 0f;
            coupled = Coupled(in cfg, in input.actuators);
            hasEnemy = !math.isnan(input.enemyYaw);
            this.action = action;
            actuators = coupled ? Actuators.InitRollout(in input.actuators, input.enemyPos, input.enemyVel) : default;
            tetherLength = input.tether.length;
            missile = cfg.wMissile > 0f && input.missile.active != 0 ? input.missile.Begin() : default;
        }

        /// <summary>Advances one step and returns its cost. Uncoupled, a live aim servo rewrites <paramref name="u"/>'s yaw; that rewritten control is what the tape keeps.</summary>
        public float Step(ref Control u, int step, in CostInput input, in Config cfg, in Dynamics dynamics)
        {
            var stepDt = cfg.StepDt(step);
            var payoff = Transition(ref u, step, stepDt, in input, in cfg, in dynamics, false,
                out var next, out var stepApplied, out var effects);
            var cost = payoff + Cost.Evaluate(state, stepApplied, applied, in input, in cfg, step, Time, in effects);
            if (missile.alive != 0)
                cost += AdvanceMissile(next, stepApplied, in input, in cfg, step, stepDt, effects.concealed, cfg.wMissile);
            Commit(next, stepApplied, stepDt);
            return cost;
        }

        /// <summary>Replays one step of a tape the solver already wrote, unscored. An uncoupled tape already holds the servo's yaw, so the replay keeps it rather than re-deriving it.</summary>
        public void Advance(Control u, int step, in CostInput input, in Config cfg, in Dynamics dynamics)
        {
            var stepDt = cfg.StepDt(step);
            Transition(ref u, step, stepDt, in input, in cfg, in dynamics, true, out var next, out var stepApplied, out var effects);
            if (missile.alive != 0)
                AdvanceMissile(next, stepApplied, in input, in cfg, step, stepDt, effects.concealed, 0f);
            Commit(next, stepApplied, stepDt);
        }

        /// <summary><see cref="Step"/> scored term by term; its total is the cost <see cref="Step"/> returns.</summary>
        public CostBreakdown StepBreakdown(ref Control u, int step, in CostInput input, in Config cfg, in Dynamics dynamics)
        {
            var stepDt = cfg.StepDt(step);
            var payoff = Transition(ref u, step, stepDt, in input, in cfg, in dynamics, false,
                out var next, out var stepApplied, out var effects);
            var terms = Cost.EvaluateBreakdown(state, stepApplied, applied, in input, in cfg, step, Time, in effects);
            terms.actuatorPayoff = payoff;
            if (missile.alive != 0)
                terms.missile = AdvanceMissile(next, stepApplied, in input, in cfg, step, stepDt, effects.concealed, cfg.wMissile);
            terms.total = payoff + terms.total + terms.missile;
            Commit(next, stepApplied, stepDt);
            return terms;
        }

        public byte Step0Mask(in ActuatorPack pack) => coupled ? Actuators.PackStep0Mask(in actuators, in pack) : (byte)0;

        internal bool ChargeFired => actuators.pendingChargeFired != 0;

        private float Transition(ref Control u, int step, float stepDt, in CostInput input, in Config cfg,
            in Dynamics dynamics, bool replay, out State next, out Control stepApplied, out Cost.StageEffects effects)
        {
            var pull = input.tether.Accel(state.pos, state.vel, Time, stepDt, dynamics.mass, ref tetherLength);
            if (coupled)
                return Actuators.StepTransition(ref actuators, in action, in input.actuators, in state, in u, in dynamics,
                    in input, in cfg, step, Time, stepDt, hasEnemy, out next, out stepApplied, out effects, !replay, pull);

            effects = Cost.StageEffects.None;
            if (!replay && input.aimReference.live)
            {
                Cost.EnemyAt(in input, step, Time, hasEnemy, out var enemyPos, out var enemyVel, out _);
                var servoAim = Cost.AimReferenceAt(in state, in input, Time, hasEnemy, enemyPos, enemyVel);
                u.yawTorque = Cost.RolloutYawTorque(in state, in servoAim, in dynamics, in cfg, stepDt);
                effects.servoAim = servoAim;
            }
            stepApplied = u;
            next = Model.Step(state, u, dynamics, stepDt, pull);
            return 0f;
        }

        private float AdvanceMissile(State next, Control stepApplied, in CostInput input, in Config cfg,
            int step, float stepDt, bool concealed, float weight)
        {
            var hullRadius = cfg.shipRadius * Cost.BankProfileScale(stepApplied.strafe, in cfg);
            return input.missile.Advance(ref missile, in state, in next, hullRadius, in input, Time,
                stepDt, concealed, step == cfg.horizon - 1, weight);
        }

        private void Commit(State next, Control stepApplied, float stepDt)
        {
            state = next;
            applied = stepApplied;
            Time += stepDt;
        }
    }
}
