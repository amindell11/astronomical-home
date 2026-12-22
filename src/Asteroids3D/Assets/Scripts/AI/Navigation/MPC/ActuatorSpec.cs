using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    public enum ResourceKind : byte
    {
        None = 0,
        Heat = 1,
        Magazine = 2,
        PerRound = 3,
        Sequential = 4,
    }

    /// <summary>
    /// Physical mechanics and live resource/phase state of one weapon or keystone slot, read by the
    /// Burst hybrid control-tape solver. Carries only real delivery physics, phase timers, and
    /// resource recovery rules, built on the AI side by <see cref="ActuatorPackBuilder"/>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ActuatorSpec
    {
        public ResourceKind resourceKind;
        public byte active;
        public byte canTriggerNow;
        public byte forceTrigger;
        public byte isChargingNow;
        public byte launchesNextStep;
        public byte isActiveNow;
        public byte needsLos;
        public byte breaksConcealment;
        public byte dropsHazard;
        public byte seeksContact;
        public byte overheated;
        public byte usesVenting;
        public byte venting;

        public float damage;
        public float projectileSpeed;
        public float beamRadius;
        public float spreadRad;
        public float maxRange;
        public float minRange;
        public float halfConeRad;
        public float breakAngleRad;
        // Charge fraction from which a charge holds through lost aim and cover.
        public float commitPoint;

        public float chargeTime;
        public float chargeRemaining;
        public float activeTime;
        public float activeRemaining;
        public float chargeThrustScale;
        public float activeThrustScale;
        public float activeSpeedScale;
        public float activeManeuverabilityScale;
        public float activeShotDamageScale;
        public float exposureScale;
        public float launchImpulse;
        public float surgeAcceleration;
        public float2 launchDir;

        public float resourceStress;
        public float stressPerUse;
        public float recoveryPerSec;
        public float coolDownDelay;
        public float coolDelayRemaining;
        public float overheatPenaltyTime;
        public float ventTo;
        public float reloadTime;
        public float nextRoundRemaining;
        public int ammoCount;
        public int maxAmmo;
        public float cooldownRemaining;
        public float chargeProgress;
        public float cadenceSeconds;

        public float hazardRadius;
        public float hazardTriggerRadius;
        public float hazardArmTime;
        public float hazardDropGap;
        public float hazardValue;

        /// <summary>Impulse each hull takes when a hooked yank lands, pulling the two together; 0 for a mount that does not yank.</summary>
        public float yankImpulse;
        public float yankDelay;
        public float yankEnginesOut;
    }

    /// <summary>Live friendly tactical hazard circle (e.g. deployed IonMine or Grenade) for Burst rollouts.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TacticalHazard
    {
        public float2 position;
        public float radius;
        public float triggerRadius;
        public float armingRemaining;
        public float expiryRemaining;
        public float value;
    }

    /// <summary>Zero-allocation fixed pack of primary, secondary, and keystone specs plus up to 4 live tactical hazards.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ActuatorPack
    {
        public const int MaxHazards = 4;

        public ActuatorSpec primary;
        public ActuatorSpec secondary;
        public ActuatorSpec keystone;
        public float targetRadius;
        public float targetMass;
        public float fireConfidence;
        public byte hazardCount;
        public TacticalHazard hazard0;
        public TacticalHazard hazard1;
        public TacticalHazard hazard2;
        public TacticalHazard hazard3;

        public bool AnyActive => primary.active != 0 || secondary.active != 0 || keystone.active != 0;

        public TacticalHazard GetHazard(int index)
        {
            switch (index)
            {
                case 0: return hazard0;
                case 1: return hazard1;
                case 2: return hazard2;
                default: return hazard3;
            }
        }

        /// <summary>Takes the first <see cref="MaxHazards"/>; later ones are left out.</summary>
        public void AddHazard(in TacticalHazard hazard)
        {
            if (hazardCount == MaxHazards) return;
            switch (hazardCount++)
            {
                case 0: hazard0 = hazard; break;
                case 1: hazard1 = hazard; break;
                case 2: hazard2 = hazard; break;
                case 3: hazard3 = hazard; break;
            }
        }
    }

    /// <summary>Per-candidate discrete actuator schedule paired with a continuous flight tape inside the hybrid MPC search.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CandidateAction
    {
        public const byte Step0PrimaryBit = 1;
        public const byte Step0SecondaryBit = 2;
        public const byte Step0KeystoneBit = 4;

        public byte primaryFire;
        public byte primaryStep;
        public byte secondaryFire;
        public byte secondaryStep;
        public byte keystoneFire;
        public byte keystoneStep;
        public byte step0Mask;

        public bool SameDiscreteMode(in CandidateAction other) =>
            primaryFire == other.primaryFire
            && primaryStep == other.primaryStep
            && secondaryFire == other.secondaryFire
            && secondaryStep == other.secondaryStep
            && keystoneFire == other.keystoneFire
            && keystoneStep == other.keystoneStep;

        public CandidateAction ShiftSteps(int elapsedSteps)
        {
            var shifted = this;
            shifted.step0Mask = 0;
            if (elapsedSteps <= 0) return shifted;

            shifted.primaryStep = (byte)math.max(0, primaryStep - elapsedSteps);

            // One-shot triggers (secondary drops / keystones) consume once their scheduled step passes.
            if (secondaryFire != 0)
            {
                if (secondaryStep < elapsedSteps)
                {
                    shifted.secondaryFire = 0;
                    shifted.secondaryStep = 0;
                }
                else
                {
                    shifted.secondaryStep = (byte)(secondaryStep - elapsedSteps);
                }
            }

            if (keystoneFire != 0)
            {
                if (keystoneStep < elapsedSteps)
                {
                    shifted.keystoneFire = 0;
                    shifted.keystoneStep = 0;
                }
                else
                {
                    shifted.keystoneStep = (byte)(keystoneStep - elapsedSteps);
                }
            }
            return shifted;
        }
    }
}
