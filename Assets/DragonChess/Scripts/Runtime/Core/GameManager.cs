using System.Collections.Generic;
using DragonChess.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DragonChess.Runtime
{
    /// <summary>
    /// Composition root. Builds the pure <see cref="GameSession"/> from the ScriptableObject data, initialises every
    /// view with it, and routes session events to popups, status chips and panels. All gameplay rules live in the
    /// session; this class only wires and forwards. Every subscription made here is undone in OnDestroy.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private GameTuning tuning;
        [SerializeField] private GameArt art;
        [SerializeField] private LevelCatalogAsset levelCatalog;

        [Header("Views")]
        [SerializeField] private BoardView board;
        [SerializeField] private EnemyView enemy;
        [SerializeField] private PlayerView player;
        [SerializeField] private HUDController hud;
        [SerializeField] private StatusEffectPanel enemyStatus;
        [SerializeField] private StatusEffectPanel playerStatus;
        [SerializeField] private DamagePopupSpawner damagePopups;
        [SerializeField] private MatchScorePopupSpawner matchPopups;
        [SerializeField] private RectTransform enemyPopupAnchor;
        [SerializeField] private GameOverPanel gameOverPanel;
        [SerializeField] private LevelSelectPanel levelSelectPanel;
        [SerializeField] private EnemyInfoPopup enemyInfoPopup;
        [SerializeField] private Button enemyInfoButton;

        private GameSession session;
        private List<LevelData> levels;

        public GameSession Session => session;

        private void Start()
        {
            levels = levelCatalog.BuildLevels();

            var config = new SessionConfig
            {
                BoardWidth = tuning.boardWidth,
                BoardHeight = tuning.boardHeight,
                PlayerMaxHP = tuning.playerMaxHP,
                EnemyAttackWindupSeconds = tuning.lungeDuration,
                EnemyAttackRecoverySeconds = tuning.lungeDuration,
                Resolution = new ResolutionSettings
                {
                    DamagePerGem = tuning.damagePerGem,
                    HighlightDelay = tuning.highlightDelay,
                    BetweenChainDelay = tuning.betweenChainDelay,
                },
            };
            session = new GameSession(config);

            // views
            board.Initialize(session, tuning, art);
            enemy.Initialize(session, tuning);
            player.Initialize(session);
            hud.Initialize(session, tuning);
            enemyStatus.Initialize(tuning.statusChipSpacing);
            playerStatus.Initialize(tuning.statusChipSpacing);
            damagePopups.Initialize(tuning.damagePopupPrewarm);
            matchPopups.Initialize(tuning.matchPopupPrewarm);
            gameOverPanel.Initialize();
            levelSelectPanel.Initialize();
            enemyInfoPopup.Initialize();

            // session -> presentation
            session.DamageDealt += OnDamageDealt;
            session.AbilityAnnounced += OnAbilityAnnounced;
            session.EnemyEffectApplied += OnEnemyEffect;
            session.PlayerEffectApplied += OnPlayerEffect;
            session.BoardGenerated += OnBoardGenerated;
            session.GameOver += OnGameOver;
            session.Player.Hit += OnPlayerHit;

            // UI -> session
            gameOverPanel.RestartRequested += OnRestartRequested;
            gameOverPanel.LevelSelectRequested += OnLevelsRequested;
            enemyInfoButton.onClick.AddListener(OnEnemyInfoClicked);

            ShowLevelSelect(); // match-3 play does not begin until a level is picked
        }

        private void Update()
        {
            if (session != null) session.Tick(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (session != null)
            {
                session.DamageDealt -= OnDamageDealt;
                session.AbilityAnnounced -= OnAbilityAnnounced;
                session.EnemyEffectApplied -= OnEnemyEffect;
                session.PlayerEffectApplied -= OnPlayerEffect;
                session.BoardGenerated -= OnBoardGenerated;
                session.GameOver -= OnGameOver;
                session.Player.Hit -= OnPlayerHit;
            }
            if (gameOverPanel != null)
            {
                gameOverPanel.RestartRequested -= OnRestartRequested;
                gameOverPanel.LevelSelectRequested -= OnLevelsRequested;
            }
            if (enemyInfoButton != null) enemyInfoButton.onClick.RemoveListener(OnEnemyInfoClicked);
        }

        // ------------------------------------------------------------------ level flow

        private void ShowLevelSelect()
        {
            session.EnterLevelSelect();
            levelSelectPanel.Show(levels, StartLevel);
        }

        private void StartLevel(int levelId)
        {
            LevelData level = levels.Find(l => l.LevelId == levelId) ?? levels[0];
            hud.SetEnemyName(level.EnemyName);
            enemy.SetPortrait(levelCatalog.PortraitFor(level.LevelId));
            levelSelectPanel.Hide();
            session.StartLevel(level);
        }

        private void OnRestartRequested()
        {
            gameOverPanel.Hide(false);
            session.Restart();
        }

        private void OnLevelsRequested()
        {
            gameOverPanel.Hide(true);
            ShowLevelSelect();
        }

        private void OnEnemyInfoClicked() => enemyInfoPopup.Show(session.CurrentLevel);

        // ------------------------------------------------------------------ session events

        private Vector2 AnchorPos => enemyPopupAnchor.anchoredPosition;

        private void OnDamageDealt(int amount, bool fromMatch)
        {
            damagePopups.Spawn(fromMatch ? "-" + amount : "-" + amount + " !", AnchorPos, !fromMatch);
        }

        private void OnAbilityAnnounced(string abilityName)
        {
            damagePopups.Spawn(abilityName, AnchorPos + new Vector2(0f, 70f), true);
        }

        private void OnEnemyEffect(GemType gem, SpecialGemType special, float seconds) =>
            enemyStatus.AddEffect(art.GetHeroIcon(gem, special), seconds);

        private void OnPlayerEffect(GemType gem, SpecialGemType special, float seconds) =>
            playerStatus.AddEffect(art.GetHeroIcon(gem, special), seconds);

        private void OnPlayerHit() => playerStatus.AddEffect(art.hitIcon, tuning.hitFlashSeconds);

        private void OnBoardGenerated()
        {
            enemyStatus.ClearAll(); // no stale stun/slow chips from a previous run
            playerStatus.ClearAll();
        }

        private void OnGameOver(bool victory, int score) => gameOverPanel.Show(victory, score);
    }
}
