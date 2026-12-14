using System;
using System.Collections.Generic;

namespace DragonChess.Core
{
    /// <summary>Tunables that the Cocos project kept in the scene (board size, player HP, pacing).</summary>
    public sealed class SessionConfig
    {
        public int BoardWidth = 8;
        public int BoardHeight = 8;
        public int PlayerMaxHP = 500;
        public float EnemyAttackWindupSeconds = 0.2f;
        public float EnemyAttackRecoverySeconds = 0.2f;
        public ResolutionSettings Resolution = new ResolutionSettings();
        /// <summary>Null = non-deterministic.</summary>
        public int? Seed;
    }

    /// <summary>
    /// Turn flow and combat glue (GameManager.ts minus scene wiring). PlayerInput -> ResolvingBoard -> PlayerInput,
    /// with Victory / Defeat as terminal states. Presentation feeds board events through <see cref="Apply"/>
    /// as it plays them; everything else (HUD, popups, status chips) listens to the events declared here.
    /// </summary>
    public sealed class GameSession
    {
        public BoardModel Board { get; }
        public PlayerState Player { get; }
        public EnemyState Enemy { get; }
        public ResolutionEngine Engine { get; }

        public GameState State { get; private set; } = GameState.PlayerInput;
        public int Score { get; private set; }
        public LevelData CurrentLevel { get; private set; }

        public event Action<GameState> StateChanged;
        /// <summary>The board was (re)generated; views should rebuild from the model.</summary>
        public event Action BoardGenerated;
        public event Action<int> ScoreChanged;
        public event Action<int> ComboChanged;
        public event Action<int, bool> DamageDealt;
        public event Action<string> AbilityAnnounced;
        public event Action<GemType, SpecialGemType, float> EnemyEffectApplied;
        public event Action<GemType, SpecialGemType, float> PlayerEffectApplied;
        /// <summary>victory, score at the moment the game ended.</summary>
        public event Action<bool, int> GameOver;

        public GameSession(SessionConfig config = null)
        {
            config = config ?? new SessionConfig();
            IRandom rng = config.Seed.HasValue ? new SystemRandom(config.Seed.Value) : new SystemRandom();
            Board = new BoardModel(config.BoardWidth, config.BoardHeight, rng);
            Engine = new ResolutionEngine(Board, config.Resolution);
            Player = new PlayerState { MaxHP = config.PlayerMaxHP };
            Enemy = new EnemyState
            {
                Target = Player,
                AttackWindupSeconds = config.EnemyAttackWindupSeconds,
                AttackRecoverySeconds = config.EnemyAttackRecoverySeconds,
            };
            Enemy.Died += OnEnemyDied;
            Player.Died += OnPlayerDied;
        }

        public bool AcceptsInput => State == GameState.PlayerInput;
        public bool IsTerminal => State == GameState.Victory || State == GameState.Defeat;

        // ------------------------------------------------------------------ level flow

        /// <summary>Level select is showing: the enemy must not attack.</summary>
        public void EnterLevelSelect()
        {
            Enemy.SetActive(false);
        }

        /// <summary>Selects a level, applies its enemy stats, then starts the match-3 round.</summary>
        public void StartLevel(LevelData level)
        {
            CurrentLevel = level;
            Enemy.ApplyLevel(level);
            StartGame();
        }

        /// <summary>Restarts the CURRENT level (same enemy/stats).</summary>
        public void Restart()
        {
            if (CurrentLevel != null) Enemy.ApplyLevel(CurrentLevel);
            StartGame();
        }

        private void StartGame()
        {
            Engine.Reset();
            Enemy.SetActive(false);
            Score = 0;
            Player.ResetCombat();
            Enemy.ResetCombat();
            Board.Generate();
            BoardGenerated?.Invoke();
            ScoreChanged?.Invoke(Score);
            SetState(GameState.PlayerInput);
            Enemy.SetActive(true); // enemy now attacks on a real-time timer
        }

        public void Tick(float dt)
        {
            Player.Tick(dt);
            Enemy.Tick(dt);
        }

        // ------------------------------------------------------------------ swap / resolution flow

        /// <summary>The player's swap is now being processed: lock the turn.</summary>
        public void BeginSwap()
        {
            if (State != GameState.PlayerInput) return;
            SetState(GameState.ResolvingBoard);
        }

        public void SwapBackCompleted()
        {
            if (IsTerminal) return;
            SetState(GameState.PlayerInput);
        }

        public IEnumerator<BoardEvent> BeginResolution(MatchInfo firstMatch) => Engine.Resolve(firstMatch);

        /// <summary>
        /// Applies the gameplay (non-visual) consequences of a board event: damage, score, status effects.
        /// Call once per event, right before playing its animation.
        /// </summary>
        public void Apply(BoardEvent e)
        {
            switch (e)
            {
                case ComboChangedEvent combo:
                    ComboChanged?.Invoke(combo.Combo);
                    break;

                case DamageEvent damage:
                    DealDamage(damage.Amount, damage.FromMatch);
                    break;

                case ScoreEvent score:
                    Score += score.Amount;
                    ScoreChanged?.Invoke(Score);
                    break;

                case AbilityEvent ability:
                    ApplyAbilityEffects(ability);
                    break;
            }
        }

        private void DealDamage(int amount, bool fromMatch)
        {
            if (amount <= 0) return;
            Enemy.TakeDamage(amount);
            if (fromMatch) Player.OnMatchDamage(amount); // lifesteal buff
            DamageDealt?.Invoke(amount, fromMatch);
        }

        private void ApplyAbilityEffects(AbilityEvent a)
        {
            AbilityDef def = a.Def;
            AbilityAnnounced?.Invoke(def.Name);

            if (def.Damage > 0) DealDamage(def.Damage, false);

            // Only stun/slow target the Enemy with a visible duration, so only those show a status chip there.
            if (def.StunSeconds > 0)
            {
                Enemy.ApplyStun(def.StunSeconds);
                EnemyEffectApplied?.Invoke(a.GemType, a.Special, def.StunSeconds);
            }
            if (def.SlowPercent > 0)
            {
                Enemy.ApplySlow(def.SlowPercent, def.SlowSeconds);
                EnemyEffectApplied?.Invoke(a.GemType, a.Special, def.SlowSeconds);
            }
            if (def.LifestealPercent > 0)
            {
                Player.ApplyLifesteal(def.LifestealPercent, def.LifestealSeconds);
                PlayerEffectApplied?.Invoke(a.GemType, a.Special, def.LifestealSeconds);
            }
            if (def.HealAmount > 0)
            {
                Player.StartHealOverTime(def.HealAmount, def.HealSeconds);
                PlayerEffectApplied?.Invoke(a.GemType, a.Special, def.HealSeconds);
            }
        }

        /// <summary>
        /// The resolution pipeline finished. Hands control back to the player and reports whether the board is
        /// dead (no possible move) and therefore needs a shuffle.
        /// </summary>
        public bool CompleteResolution()
        {
            if (IsTerminal) return false;
            if (Enemy.CurrentHP <= 0) return false; // death handler already ran
            if (Player.CurrentHP <= 0) return false;

            SetState(GameState.PlayerInput);
            return !Board.HasPossibleMoves();
        }

        // ------------------------------------------------------------------ end of game

        private void OnEnemyDied()
        {
            if (IsTerminal) return;
            Enemy.SetActive(false);
            SetState(GameState.Victory);
            GameOver?.Invoke(true, Score);
        }

        private void OnPlayerDied()
        {
            if (IsTerminal) return;
            Enemy.SetActive(false);
            SetState(GameState.Defeat);
            GameOver?.Invoke(false, Score);
        }

        private void SetState(GameState newState)
        {
            State = newState;
            StateChanged?.Invoke(newState);
        }
    }
}
