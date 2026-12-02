using System;
using System.Collections;
using Asteroids.Spawning;
using JetBrains.Annotations;
using Ships;
using Substrate;
using UnityEngine;
using Utils;

namespace Asteroids.Fragnetics
{

    public class Fragger : MonoBehaviour
    {
        [SerializeField] private AsteroidFragSettings asteroidFragAsteroidFragSettings;
        private Calculator calc;

        private void Awake()
        {
            calc = new Calculator(asteroidFragAsteroidFragSettings);
        }

        /// <summary>
        /// Public entry point with explosion callback for delayed explosion option
        /// </summary>
        /// <param name="shrapnelThrower">The ship whose Shrapnel rocks throws the fragments; null for an ordinary break.</param>
        public void CreateFragments(AsteroidController asteroid, uint breakSeed, HitData hit, Ship shrapnelThrower,
            Action<Frag[]> onFragment = null)
        {
            var ast = new AsteroidData(asteroid);
            StartCoroutine(CreateFragmentsWithPlaceholders(ast, hit, breakSeed, asteroid.AsteroidSpawner, shrapnelThrower, onFragment));
        }

        public void CancelPending() => StopAllCoroutines();

        private IEnumerator CreateFragmentsWithPlaceholders(AsteroidData ast, HitData hit, uint breakSeed, AsteroidSpawner spawn,
            [CanBeNull] Ship shrapnelThrower, [CanBeNull] Action<Frag[]> onFragment = null)
        {
            var rng = new DeterministicRandom(breakSeed);
            var frags = calc.GenerateFragments(ast, ref rng);
            var momentum = calc.CalculateInitialMomentum(ast, hit);
            calc.CalculatePlaceholderPhysics(ast, hit, frags, ref rng);
            // OnFragmentSpawned can destroy the thrower before settle applies Throw.
            var shrapnel = shrapnelThrower ? shrapnelThrower.ShrapnelRocks : null;
            var away = shrapnelThrower ? GamePlane.WorldDirOnPlane(ast.Position - shrapnelThrower.transform.position) : Vector3.zero;
            var placeholders = SpawnPlaceholderFragments(frags, spawn, shrapnelThrower, ref rng);
            onFragment += OnFrag;
            yield return null;
            yield return StartCoroutine(calc.CoCalculateFragmentPhysics(
                ast,
                hit,
                frags,
                momentum,
                onFragment,
                ref rng
            ));

            void OnFrag(Frag[] f)
            {
                shrapnel?.Throw(f, ast.Velocity, away);
                UpdatePlaceholderFragments(placeholders, f);
            }
        }

        private static (AsteroidController rock, int epoch)[] SpawnPlaceholderFragments(Frag[] frags, AsteroidSpawner spawn,
            [CanBeNull] Ship shrapnelThrower, ref DeterministicRandom rng)
        {
            var fragments = new (AsteroidController rock, int epoch)[frags.Length];
            for (var i = 0; i < frags.Length; i++)
                fragments[i] = spawn.SpawnFragment(frags[i], ref rng, shrapnelThrower);
            return fragments;
        }

        private static void UpdatePlaceholderFragments((AsteroidController rock, int epoch)[] fragments, Frag[] frags)
        {
            for (var i = 0; i < fragments.Length; i++)
            {
                var (rock, epoch) = fragments[i];
                // Settle applies only while this spawn still holds the component.
                if (!rock || !rock.gameObject.activeSelf || rock.SpawnEpoch != epoch)
                    continue;
                rock.UpdateKinematics(frags[i].Velocity, frags[i].Spin);
            }
        }
    }
}
