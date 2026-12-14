using System;

namespace DragonChess.Core
{
    /// <summary>
    /// Enemy HP and its real-time attack timer (EnemyCombat.ts). Tick() counts the attack interval down while the
    /// enemy is active, not stunned/slowed and not mid-attack, independent of whether the player is mid-match.
    ///
    /// The attack itself (wind-up, hit, recovery) is driven by this class's own clock rather than by tween
    /// callbacks, so gameplay never waits on an animation. The view plays the lunge on <see cref="AttackStarted"/>.
    /// Deactivating the enemy (victory/defeat/restart) cancels a pending hit.
    /// </summary>
    public sealed class EnemyState
    {
        private enum AttackPhase { Idle, Windup, Recovery }

        public int MaxHP = 200;
        public int AttackDamage = 10;
        public float AttackInterval = 4f;
        public int CurrentHP;

        /// <summary>Seconds from the attack starting until the damage lands (original: lungeDuration, 0.2).</summary>
        public float AttackWindupSeconds = 0.2f;
        /// <summary>Seconds after the hit during which the enemy cannot start another attack (original: lungeDuration, 0.2).</summary>
        public float AttackRecoverySeconds = 0.2f;

        public PlayerState Target;

        private bool active;
        private AttackPhase phase = AttackPhase.Idle;
        private float phaseTimer;
        private float attackTimer;
        private float stunRemaining;
        private float slowRemaining;
        private float slowPercent;

        public event Action<int, int> HpChanged;
        public event Action Hit;
        public event Action Died;
        public event Action AttackStarted;
        public event Action AttackHit;
        public event Action AttackCompleted;

        public bool IsActive => active;
        public bool IsAttacking => phase != AttackPhase.Idle;
        public bool IsStunned => stunRemaining > 0f;
        public float StunRemaining => stunRemaining;
        public float SlowRemaining => slowRemaining;
        public float AttackTimer => attackTimer;

        public void ApplyLevel(LevelData level)
        {
            MaxHP = level.EnemyHP;
            AttackDamage = level.EnemyDamage;
            AttackInterval = level.AttackInterval;
        }

        /// <summary>The attack timer only runs while active (on at game start, off on victory/defeat/level select).</summary>
        public void SetActive(bool value)
        {
            active = value;
            if (!value)
            {
                phase = AttackPhase.Idle; // cancels an in-flight attack so it cannot land after victory/defeat/restart
                phaseTimer = 0f;
            }
        }

        /// <summary>Enemy cannot attack for seconds (timer paused). A longer stun wins over a shorter one.</summary>
        public void ApplyStun(float seconds)
        {
            stunRemaining = Math.Max(stunRemaining, seconds);
        }

        /// <summary>Attack timer runs at (100 - percent)% speed for seconds. 100% = frozen. A stronger slow wins.</summary>
        public void ApplySlow(float percent, float seconds)
        {
            if (slowRemaining <= 0f || percent >= slowPercent) slowPercent = percent;
            slowRemaining = Math.Max(slowRemaining, seconds);
        }

        public void Tick(float dt)
        {
            if (!active || CurrentHP <= 0) return;

            if (phase != AttackPhase.Idle)
            {
                AdvanceAttack(dt);
                return;
            }

            if (stunRemaining > 0f)
            {
                stunRemaining = Math.Max(0f, stunRemaining - dt);
                return;
            }

            float speed = 1f;
            if (slowRemaining > 0f)
            {
                slowRemaining = Math.Max(0f, slowRemaining - dt);
                speed = Math.Max(0f, 1f - slowPercent / 100f);
            }

            attackTimer += dt * speed;
            if (attackTimer >= AttackInterval)
            {
                attackTimer = 0f;
                BeginAttack();
            }
        }

        private void BeginAttack()
        {
            phase = AttackPhase.Windup;
            phaseTimer = 0f;
            AttackStarted?.Invoke();
        }

        private void AdvanceAttack(float dt)
        {
            phaseTimer += dt;

            if (phase == AttackPhase.Windup && phaseTimer >= AttackWindupSeconds)
            {
                phaseTimer -= AttackWindupSeconds;
                phase = AttackPhase.Recovery;
                Target?.TakeDamage(AttackDamage); // may end the game and deactivate us (phase -> Idle)
                AttackHit?.Invoke();
            }

            if (phase == AttackPhase.Recovery && phaseTimer >= AttackRecoverySeconds)
            {
                phase = AttackPhase.Idle;
                phaseTimer = 0f;
                AttackCompleted?.Invoke();
            }
        }

        public void ResetCombat()
        {
            attackTimer = 0f;
            stunRemaining = 0f;
            slowRemaining = 0f;
            slowPercent = 0f;
            phase = AttackPhase.Idle;
            phaseTimer = 0f;
            CurrentHP = MaxHP;
            HpChanged?.Invoke(CurrentHP, MaxHP);
        }

        public void TakeDamage(int amount)
        {
            if (CurrentHP <= 0) return;

            CurrentHP = Math.Max(0, CurrentHP - amount);
            HpChanged?.Invoke(CurrentHP, MaxHP);
            Hit?.Invoke();
            if (CurrentHP <= 0) Died?.Invoke();
        }
    }
}
