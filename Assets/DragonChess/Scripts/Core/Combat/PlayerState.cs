using System;

namespace DragonChess.Core
{
    /// <summary>
    /// Player-side HP and timed buffs (PlayerCombat.ts without the shake tween). Receives incoming damage from
    /// the enemy and reports HP changes; visuals subscribe to the events.
    /// </summary>
    public sealed class PlayerState
    {
        public int MaxHP = 500;
        public int CurrentHP;

        private float lifestealPercent;
        private float lifestealRemaining;
        private float healRate;      // HP per second while Cold Embrace is active
        private float healRemaining;
        private float healCarry;     // fractional HP not yet applied

        public event Action<int, int> HpChanged;
        public event Action Hit;
        public event Action Died;

        /// <summary>Cold Embrace: immune to enemy attacks while it is healing.</summary>
        public bool IsImmune => healRemaining > 0f;
        public bool LifestealActive => lifestealRemaining > 0f;

        /// <summary>Broodmother Insatiable Hunger: heal percent% of match damage dealt for seconds.</summary>
        public void ApplyLifesteal(float percent, float seconds)
        {
            lifestealPercent = percent;
            lifestealRemaining = seconds;
        }

        /// <summary>Called with plain match damage only (not ability damage).</summary>
        public void OnMatchDamage(int amount)
        {
            if (lifestealRemaining > 0f) Heal(DamageFormulas.JsRound(amount * (double)lifestealPercent / 100.0));
        }

        /// <summary>Winter Wyvern Cold Embrace: heal amount evenly over seconds; immune to enemy attacks meanwhile.</summary>
        public void StartHealOverTime(float amount, float seconds)
        {
            healRate = amount / seconds;
            healRemaining = seconds;
        }

        public void Heal(int amount)
        {
            if (CurrentHP <= 0 || amount <= 0) return;
            int before = CurrentHP;
            CurrentHP = Math.Min(MaxHP, CurrentHP + amount);
            if (CurrentHP != before) HpChanged?.Invoke(CurrentHP, MaxHP);
        }

        public void Tick(float dt)
        {
            if (CurrentHP <= 0) return;

            if (lifestealRemaining > 0f) lifestealRemaining = Math.Max(0f, lifestealRemaining - dt);

            if (healRemaining > 0f)
            {
                float step = Math.Min(dt, healRemaining);
                healRemaining -= step;
                healCarry += healRate * step;
                int whole = (int)Math.Floor(healCarry);
                if (whole > 0)
                {
                    healCarry -= whole;
                    Heal(whole);
                }
            }
        }

        public void ResetCombat()
        {
            lifestealPercent = 0f;
            lifestealRemaining = 0f;
            healRate = 0f;
            healRemaining = 0f;
            healCarry = 0f;
            CurrentHP = MaxHP;
            HpChanged?.Invoke(CurrentHP, MaxHP);
        }

        public void TakeDamage(int amount)
        {
            if (CurrentHP <= 0) return;
            if (IsImmune) return; // Cold Embrace

            CurrentHP = Math.Max(0, CurrentHP - amount);
            HpChanged?.Invoke(CurrentHP, MaxHP);
            Hit?.Invoke();
            if (CurrentHP <= 0) Died?.Invoke();
        }
    }
}
