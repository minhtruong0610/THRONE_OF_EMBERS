using System.IO;
using DragonChess.Core;
using DragonChess.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem.UI;
#endif

namespace DragonChess.EditorTools
{
    /// <summary>
    /// Generates every Unity asset that cannot be authored as plain text without the editor: sprite import settings,
    /// ScriptableObjects, prefabs, the Game scene and its serialized references. Idempotent: running it again rebuilds
    /// the generated assets from scratch. Runs automatically once when the scene is missing.
    /// Menu: Dragon Chess > Build Project Assets.   CLI: -executeMethod DragonChess.EditorTools.DragonChessProjectBuilder.BuildAllBatch
    /// </summary>
    public static class DragonChessProjectBuilder
    {
        public const string Root = "Assets/DragonChess";
        public const string ScenePath = Root + "/Scenes/Game.unity";

        private const string GemsDir = Root + "/Art/Gems/";
        private const string HeroesDir = Root + "/Art/Heroes/";
        private const string UiDir = Root + "/Art/UI/";

        private static Font font;
        private static Sprite uiSprite, knobSprite, whiteSprite;

        [MenuItem("Dragon Chess/Build Project Assets")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(Root + "/Data");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Scenes");

            CreateWhiteTexture();
            AssetDatabase.Refresh();
            ConfigureSprites();

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "white.png");

            Material glowMat = CreateGlowMaterial();
            GameTuning tuning = CreateAsset<GameTuning>(Root + "/Data/GameTuning.asset");
            GameArt art = CreateGameArt();
            LevelCatalogAsset levels = CreateLevels();

            GemView gemPrefab = BuildGemPrefab(art, glowMat);
            StatusEffectItem chipPrefab = BuildStatusChipPrefab(art);
            DamagePopup damagePrefab = BuildDamagePopupPrefab();
            MatchScorePopup matchPrefab = BuildMatchPopupPrefab();

            BuildScene(tuning, art, levels, gemPrefab, chipPrefab, damagePrefab, matchPrefab);

            PlayerSettings.productName = "Dragon Chess";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DragonChess] Project assets built. Open " + ScenePath + " and press Play.");
        }

        public static void BuildAllBatch()
        {
            BuildAll();
            EditorApplication.Exit(0);
        }

        // ================================================================== textures

        private static void CreateWhiteTexture()
        {
            string path = UiDir + "white.png";
            if (File.Exists(path)) return;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>Sprite (2D and UI), no mipmaps, alpha as transparency, full-rect mesh. Large art uses high-quality compression.</summary>
        private static void ConfigureSprites()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Art" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 1024;
                importer.textureCompression = path.Contains("/UI/") ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
            }
        }

        private static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogError("[DragonChess] Missing sprite: " + path);
            return s;
        }

        // ================================================================== data assets

        private static T CreateAsset<T>(string path) where T : ScriptableObject
        {
            AssetDatabase.DeleteAsset(path);
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material CreateGlowMaterial()
        {
            string path = Root + "/Materials/GemGlowAdditive.mat";
            AssetDatabase.DeleteAsset(path);
            Shader shader = Shader.Find("DragonChess/UIAdditive");
            if (shader == null) Debug.LogError("[DragonChess] Shader DragonChess/UIAdditive not found.");
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static SpriteSet MakeSet(string dir, string baseName, string suffix4, string suffix5)
        {
            return new SpriteSet
            {
                normal = LoadSprite(dir + baseName + ".png"),
                match4 = LoadSprite(dir + baseName + suffix4 + ".png"),
                match5 = LoadSprite(dir + baseName + suffix5 + ".png"),
            };
        }

        private static GameArt CreateGameArt()
        {
            GameArt art = CreateAsset<GameArt>(Root + "/Data/GameArt.asset");

            // index = (int)GemType: Red, Blue, Green, Yellow, Purple, White
            string[] gemNames = { "red", "blue", "green", "yellow", "purple", "white" };
            art.gems = new SpriteSet[gemNames.Length];
            for (int i = 0; i < gemNames.Length; i++) art.gems[i] = MakeSet(GemsDir, gemNames[i], "_match4", "_match5");

            // index = (int)HeroId: Lina, Broodmother, CrystalMaiden, Lich, VengefulSpirit, WinterWyvern
            string[] heroNames = { "Fire", "Spider", "Crystal", "Ice", "Vengeance", "Winter" };
            art.heroIcons = new SpriteSet[heroNames.Length];
            for (int i = 0; i < heroNames.Length; i++) art.heroIcons[i] = MakeSet(HeroesDir, heroNames[i], "_4", "_5");

            art.specialGlow = LoadSprite(GemsDir + "glow.png");
            art.hitIcon = LoadSprite(UiDir + "hit_impact.png");
            art.statusBarBackground = LoadSprite(UiDir + "status_bar_bg.png");
            art.statusBarFill = LoadSprite(UiDir + "status_bar_fill.png");
            EditorUtility.SetDirty(art);
            return art;
        }

        private static LevelCatalogAsset CreateLevels()
        {
            LevelCatalogAsset asset = CreateAsset<LevelCatalogAsset>(Root + "/Data/LevelCatalog.asset");
            asset.levels.Clear();
            // Same numbers as LevelData.ts. HeroId.WinterWyvern is intentionally unused (held in reserve).
            asset.levels.Add(new LevelEntry { enemyName = "Fire Mage", hero = HeroId.Lina, enemyHP = 120, enemyDamage = 8, attackInterval = 4.5f, portrait = LoadSprite(HeroesDir + "Fire.png") });
            asset.levels.Add(new LevelEntry { enemyName = "Spider Queen", hero = HeroId.Broodmother, enemyHP = 160, enemyDamage = 9, attackInterval = 4.2f, portrait = LoadSprite(HeroesDir + "Spider.png") });
            asset.levels.Add(new LevelEntry { enemyName = "Crystal Mage", hero = HeroId.CrystalMaiden, enemyHP = 200, enemyDamage = 10, attackInterval = 4.0f, portrait = LoadSprite(HeroesDir + "Crystal.png") });
            asset.levels.Add(new LevelEntry { enemyName = "Frost Warrior", hero = HeroId.Lich, enemyHP = 240, enemyDamage = 11, attackInterval = 3.8f, portrait = LoadSprite(HeroesDir + "Ice.png") });
            asset.levels.Add(new LevelEntry { enemyName = "Vengeful Spirit", hero = HeroId.VengefulSpirit, enemyHP = 280, enemyDamage = 12, attackInterval = 3.5f, portrait = LoadSprite(HeroesDir + "Vengeance.png") });
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // ================================================================== UI construction helpers

        private static RectTransform NewRect(string name, Transform parent, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool raycast, Image.Type type = Image.Type.Simple)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = type;
            img.raycastTarget = raycast;
            return img;
        }

        private static Text AddText(Transform parent, string name, string text, int size, Vector2 pos, Vector2 box, Color color,
            bool bold = false, bool outline = false, float outlineWidth = 2f, TextAnchor align = TextAnchor.MiddleCenter)
        {
            RectTransform rt = NewRect(name, parent, box, pos);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            t.raycastTarget = false;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = Color.black;
                o.effectDistance = new Vector2(outlineWidth, -outlineWidth);
            }
            return t;
        }

        private static Button AddButton(Transform parent, string name, string label, Vector2 size, Vector2 pos, int fontSize, Color labelColor, bool outline = false)
        {
            RectTransform rt = NewRect(name, parent, size, pos);
            AddImage(rt, uiSprite, Color.white, true, Image.Type.Sliced);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = rt.GetComponent<Image>();
            Text t = AddText(rt, "Label", label, fontSize, Vector2.zero, size, labelColor, false, outline);
            Stretch(t.rectTransform);
            return button;
        }

        private static void Link(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) { Debug.LogError("[DragonChess] Missing serialized field '" + property + "' on " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T SavePrefab<T>(GameObject root, string path) where T : Component
        {
            AssetDatabase.DeleteAsset(path);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<T>();
        }

        // ================================================================== prefabs

        private static GemView BuildGemPrefab(GameArt art, Material glowMat)
        {
            var root = new GameObject("Gem", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(90f, 90f);
            var group = root.AddComponent<CanvasGroup>();
            AddImage(rt, null, new Color(1f, 1f, 1f, 0f), true); // invisible full-cell hit area (the Cocos node was 90x90)

            RectTransform glowRt = NewRect("Glow", rt, new Vector2(150f, 150f), Vector2.zero);
            Image glow = AddImage(glowRt, art.specialGlow, Color.white, false);
            glow.material = glowMat;
            glowRt.gameObject.SetActive(false);

            RectTransform iconRt = NewRect("Icon", rt, new Vector2(80f, 80f), Vector2.zero);
            Image icon = AddImage(iconRt, art.gems[(int)GemType.Blue].normal, Color.white, false);
            icon.preserveAspect = false;

            Text label = AddText(rt, "SpecialLabel", "4", 40, Vector2.zero, new Vector2(60f, 60f), Color.white, true, true);
            label.gameObject.SetActive(false);

            var view = root.AddComponent<GemView>();
            Link(view, "icon", icon);
            Link(view, "glow", glow);
            Link(view, "label", label);
            Link(view, "group", group);
            return SavePrefab<GemView>(root, Root + "/Prefabs/Gem.prefab");
        }

        private static StatusEffectItem BuildStatusChipPrefab(GameArt art)
        {
            var root = new GameObject("StatusEffectItem", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(64f, 86f);

            Image icon = AddImage(NewRect("Icon", rt, new Vector2(52f, 52f), new Vector2(0f, 15f)), null, Color.white, false);

            RectTransform barBg = NewRect("BarBG", rt, new Vector2(52f, 8f), new Vector2(0f, -20f));
            AddImage(barBg, art.statusBarBackground, Color.white, false);
            RectTransform barFillRt = NewRect("BarFill", barBg, new Vector2(52f, 8f), Vector2.zero);
            Stretch(barFillRt);
            Image fill = AddImage(barFillRt, art.statusBarFill, Color.white, false);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;

            Text time = AddText(rt, "TimeLabel", string.Empty, 13, new Vector2(0f, -36f), new Vector2(64f, 20f), Color.white, true, true);

            var item = root.AddComponent<StatusEffectItem>();
            Link(item, "icon", icon);
            Link(item, "barFill", fill);
            Link(item, "timeLabel", time);
            return SavePrefab<StatusEffectItem>(root, Root + "/Prefabs/StatusEffectItem.prefab");
        }

        private static DamagePopup BuildDamagePopupPrefab()
        {
            var root = new GameObject("DamagePopup", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(90f, 90f);
            var group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Text label = AddText(rt, "Label", "label", 20, Vector2.zero, new Vector2(160f, 40f), Color.white);
            var popup = root.AddComponent<DamagePopup>();
            Link(popup, "label", label);
            Link(popup, "group", group);
            return SavePrefab<DamagePopup>(root, Root + "/Prefabs/DamagePopup.prefab");
        }

        private static MatchScorePopup BuildMatchPopupPrefab()
        {
            var root = new GameObject("MatchScorePopup", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(160f, 70f);
            var group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Text title = AddText(rt, "TitleLabel", "Match", 24, new Vector2(0f, 16f), new Vector2(160f, 30f), Color.white, true, true, 3f);
            Text score = AddText(rt, "ScoreLabel", "+100", 30, new Vector2(0f, -16f), new Vector2(160f, 36f), new Color32(255, 214, 90, 255), true, true, 3f);
            var popup = root.AddComponent<MatchScorePopup>();
            Link(popup, "titleLabel", title);
            Link(popup, "scoreLabel", score);
            Link(popup, "group", group);
            return SavePrefab<MatchScorePopup>(root, Root + "/Prefabs/MatchScorePopup.prefab");
        }

        // ================================================================== scene

        private static HpBarView BuildHpBar(Transform parent, string name, Vector2 pos, Color fillColor)
        {
            RectTransform rt = NewRect(name, parent, new Vector2(200f, 20f), pos);
            AddImage(rt, uiSprite, new Color32(45, 45, 50, 255), false, Image.Type.Sliced);

            RectTransform fillRt = NewRect("Fill", rt, new Vector2(200f, 20f), Vector2.zero);
            Stretch(fillRt);
            Image fill = AddImage(fillRt, whiteSprite, fillColor, false);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;

            RectTransform handle = NewRect("Handle", rt, new Vector2(32f, 32f), new Vector2(100f, 0f));
            AddImage(handle, knobSprite, Color.white, false);

            var bar = rt.gameObject.AddComponent<HpBarView>();
            Link(bar, "track", rt);
            Link(bar, "fill", fill);
            Link(bar, "handle", handle);
            return bar;
        }

        private static StatusEffectPanel BuildStatusPanel(Transform parent, string name, Vector2 pos, StatusEffectItem prefab)
        {
            RectTransform rt = NewRect(name, parent, new Vector2(320f, 90f), pos);
            var panel = rt.gameObject.AddComponent<StatusEffectPanel>();
            Link(panel, "itemPrefab", prefab);
            Link(panel, "container", rt);
            return panel;
        }

        private static void BuildScene(GameTuning tuning, GameArt art, LevelCatalogAsset levels, GemView gemPrefab,
            StatusEffectItem chipPrefab, DamagePopup damagePrefab, MatchScorePopup matchPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- camera (solid black, like the Cocos camera)
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;

            // --- event system
            var esGo = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var module = esGo.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif

            // --- canvas (reference 1280x720; Expand = never crop the 720px-tall board)
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvasRt = (RectTransform)canvasGo.transform;

            // BG
            RectTransform bg = NewRect("BG", canvasRt, new Vector2(1280f, 720f), Vector2.zero);
            Stretch(bg);
            AddImage(bg, null, Color.black, false);

            // Board
            RectTransform boardRt = NewRect("Board", canvasRt, new Vector2(720f, 720f), Vector2.zero);
            RectTransform boardRoot = NewRect("BoardRoot", boardRt, new Vector2(720f, 720f), Vector2.zero);
            RectTransform matchPopupsRt = NewRect("MatchScorePopups", boardRt, new Vector2(100f, 100f), Vector2.zero);
            var matchSpawner = matchPopupsRt.gameObject.AddComponent<MatchScorePopupSpawner>();
            Link(matchSpawner, "container", matchPopupsRt);
            Link(matchSpawner, "popupPrefab", matchPrefab);

            var boardView = boardRt.gameObject.AddComponent<BoardView>();
            Link(boardView, "gemRoot", boardRoot);
            Link(boardView, "gemPrefab", gemPrefab);
            Link(boardView, "matchPopups", matchSpawner);
            Link(boardView, "canvas", canvas);

            // HUD (+ enemy / player areas)
            RectTransform hudRt = NewRect("HUD", canvasRt, new Vector2(1280f, 720f), Vector2.zero);
            Stretch(hudRt);
            var hudCtrl = hudRt.gameObject.AddComponent<HUDController>();

            Text combo = AddText(hudRt, "ComboLabel", string.Empty, 20, new Vector2(-500f, -226.7f), new Vector2(200f, 30f), Color.white);
            Text score = AddText(hudRt, "ScoreLabel", "SCORE\n0", 20, new Vector2(-500f, -260f), new Vector2(200f, 50f), Color.white);
            AddButton(hudRt, "PauseButton", "Pause", new Vector2(100f, 40f), new Vector2(577.7f, -331.5f), 20, Color.black); // inert in the original too

            // enemy
            RectTransform enemyArea = NewRect("EnemyArea", hudRt, Vector2.zero, new Vector2(500f, 0f));
            RectTransform enemyVisual = NewRect("EnemyVisual", enemyArea, Vector2.zero, Vector2.zero);
            RectTransform portraitRt = NewRect("Portrait", enemyVisual, new Vector2(100f, 100f), new Vector2(0f, 108.741f));
            Image portrait = AddImage(portraitRt, null, Color.white, false);
            portrait.enabled = false;
            var enemyView = enemyArea.gameObject.AddComponent<EnemyView>();
            Link(enemyView, "visual", enemyVisual);
            Link(enemyView, "portrait", portrait);
            StatusEffectPanel enemyStatus = BuildStatusPanel(enemyArea, "EnemyStatusPanel", new Vector2(0f, -80f), chipPrefab);
            HpBarView enemyBar = BuildHpBar(enemyArea, "EnemyHPBar", new Vector2(0f, -150f), new Color32(210, 60, 60, 255));
            Text enemyName = AddText(enemyArea, "EnemyNameLabel", "Enemy", 24, new Vector2(-20f, 200f), new Vector2(240f, 42f), Color.white, true, true);
            Button infoButton = AddButton(enemyArea, "EnemyInfoButton", "i", new Vector2(34f, 34f), new Vector2(120f, 200f), 20, Color.black, true);

            // player
            RectTransform playerArea = NewRect("PlayerArea", hudRt, Vector2.zero, new Vector2(-500f, 0f));
            RectTransform playerVisual = NewRect("PlayerVisual", playerArea, Vector2.zero, Vector2.zero);
            var playerView = playerArea.gameObject.AddComponent<PlayerView>();
            Link(playerView, "visual", playerVisual);
            StatusEffectPanel playerStatus = BuildStatusPanel(playerArea, "PlayerStatusPanel", new Vector2(0f, -80f), chipPrefab);
            HpBarView playerBar = BuildHpBar(playerArea, "PlayerHPBar", new Vector2(0f, -150f), new Color32(70, 200, 90, 255));

            RectTransform damagePopupsRt = NewRect("DamagePopups", hudRt, new Vector2(100f, 100f), Vector2.zero);
            var damageSpawner = damagePopupsRt.gameObject.AddComponent<DamagePopupSpawner>();
            Link(damageSpawner, "container", damagePopupsRt);
            Link(damageSpawner, "popupPrefab", damagePrefab);

            Link(hudCtrl, "playerHpBar", playerBar);
            Link(hudCtrl, "enemyHpBar", enemyBar);
            Link(hudCtrl, "comboText", combo);
            Link(hudCtrl, "scoreText", score);
            Link(hudCtrl, "enemyNameLabel", enemyName);

            // Game over panel
            RectTransform goRt = NewRect("GameOverPanel", canvasRt, new Vector2(1280f, 720f), Vector2.zero);
            goRt.gameObject.AddComponent<CanvasGroup>();
            RectTransform goRoot = NewRect("Root", goRt, new Vector2(100f, 100f), Vector2.zero);
            AddImage(NewRect("BG", goRoot, new Vector2(500f, 300f), Vector2.zero), whiteSprite, new Color32(124, 124, 124, 255), true);
            Text headline = AddText(goRoot, "HeadlineLabel", "VICTORY", 40, new Vector2(0f, 86f), new Vector2(400f, 60f), Color.white);
            Text goScore = AddText(goRoot, "ScoreLabel", "Score: 0", 40, new Vector2(0f, 9.4f), new Vector2(400f, 60f), Color.white);
            Button restart = AddButton(goRoot, "RestartButton", "Restart", new Vector2(100f, 40f), new Vector2(0f, -75f), 20, Color.black);
            Button levelsBtn = AddButton(goRoot, "LevelsButton", "Levels", new Vector2(100f, 36f), new Vector2(0f, -125f), 18, Color.black, true);
            var gameOver = goRt.gameObject.AddComponent<GameOverPanel>();
            Link(gameOver, "panelRoot", goRoot);
            Link(gameOver, "headlineText", headline);
            Link(gameOver, "scoreText", goScore);
            Link(gameOver, "restartButton", restart);
            Link(gameOver, "levelsButton", levelsBtn);

            // Level select
            RectTransform lsRt = NewRect("LevelSelectPanel", canvasRt, new Vector2(1280f, 720f), Vector2.zero);
            RectTransform lsDim = NewRect("Dim", lsRt, new Vector2(1280f, 720f), Vector2.zero);
            Stretch(lsDim);
            AddImage(lsDim, whiteSprite, new Color32(20, 20, 20, 220), true);
            AddText(lsRt, "TitleLabel", "Select Level", 32, new Vector2(0f, 260f), new Vector2(500f, 50f), new Color32(255, 224, 120, 255), true, true);
            RectTransform lsContainer = NewRect("ButtonContainer", lsRt, new Vector2(400f, 600f), new Vector2(0f, 60f));
            Button lsTemplate = AddButton(lsContainer, "ButtonTemplate", "Level 1   -   Enemy", new Vector2(360f, 70f), Vector2.zero, 22, new Color32(20, 20, 20, 255), true);
            lsTemplate.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
            var levelSelect = lsRt.gameObject.AddComponent<LevelSelectPanel>();
            Link(levelSelect, "buttonTemplate", lsTemplate);
            Link(levelSelect, "buttonContainer", lsContainer);

            // Enemy info popup
            RectTransform eiRt = NewRect("EnemyInfoPopup", canvasRt, new Vector2(1280f, 720f), Vector2.zero);
            eiRt.gameObject.AddComponent<CanvasGroup>();
            RectTransform eiDim = NewRect("Dim", eiRt, new Vector2(1280f, 720f), Vector2.zero);
            Stretch(eiDim);
            AddImage(eiDim, whiteSprite, new Color32(20, 20, 20, 220), true);
            RectTransform eiPanel = NewRect("PanelRoot", eiRt, new Vector2(520f, 420f), Vector2.zero);
            AddImage(NewRect("BG", eiPanel, new Vector2(520f, 420f), Vector2.zero), whiteSprite, new Color32(60, 55, 50, 255), true);
            Text eiName = AddText(eiPanel, "NameLabel", "Enemy Name", 28, new Vector2(0f, 170f), new Vector2(480f, 46f), new Color32(255, 224, 120, 255), true, true);
            Text eiStats = AddText(eiPanel, "StatsLabel", "HP 0   DMG 0   Attacks every 0s", 18, new Vector2(0f, 120f), new Vector2(480f, 34f), new Color32(230, 230, 230, 255), false, true);
            Text eiM4 = AddText(eiPanel, "Match4Label", "Match 4 - Ability\nDescription", 18, new Vector2(0f, 40f), new Vector2(460f, 90f), Color.white, false, true, 2f, TextAnchor.MiddleLeft);
            Text eiM5 = AddText(eiPanel, "Match5Label", "Match 5 - Ability\nDescription", 18, new Vector2(0f, -60f), new Vector2(460f, 90f), Color.white, false, true, 2f, TextAnchor.MiddleLeft);
            Button eiClose = AddButton(eiPanel, "CloseButton", "Close", new Vector2(120f, 40f), new Vector2(0f, -165f), 18, Color.black, true);
            var enemyInfo = eiRt.gameObject.AddComponent<EnemyInfoPopup>();
            Link(enemyInfo, "panelRoot", eiPanel);
            Link(enemyInfo, "nameLabel", eiName);
            Link(enemyInfo, "statsLabel", eiStats);
            Link(enemyInfo, "match4Label", eiM4);
            Link(enemyInfo, "match5Label", eiM5);
            Link(enemyInfo, "closeButton", eiClose);

            // Game manager (composition root)
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            Link(gm, "tuning", tuning);
            Link(gm, "art", art);
            Link(gm, "levelCatalog", levels);
            Link(gm, "board", boardView);
            Link(gm, "enemy", enemyView);
            Link(gm, "player", playerView);
            Link(gm, "hud", hudCtrl);
            Link(gm, "enemyStatus", enemyStatus);
            Link(gm, "playerStatus", playerStatus);
            Link(gm, "damagePopups", damageSpawner);
            Link(gm, "matchPopups", matchSpawner);
            Link(gm, "enemyPopupAnchor", enemyArea);
            Link(gm, "gameOverPanel", gameOver);
            Link(gm, "levelSelectPanel", levelSelect);
            Link(gm, "enemyInfoPopup", enemyInfo);
            Link(gm, "enemyInfoButton", infoButton);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }

    /// <summary>Builds the generated assets once, automatically, when the project is first opened.</summary>
    [InitializeOnLoad]
    internal static class DragonChessAutoBuild
    {
        static DragonChessAutoBuild()
        {
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(DragonChessProjectBuilder.ScenePath)) DragonChessProjectBuilder.BuildAll();
        }
    }
}
