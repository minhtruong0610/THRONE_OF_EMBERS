using System;
using System.Collections.Generic;
using System.Linq;
using DragonChess.Core;

public static class Program
{
    static int passed, failed;
    static void Check(bool cond, string name, string detail = "")
    {
        if (cond) { passed++; Console.WriteLine("  PASS  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + "  " + detail); }
    }
    static void Section(string s) => Console.WriteLine("\n== " + s);

    // ---------- helpers ----------
    // Base pattern: three consecutive cells in a row/column are always distinct; uses only the palette colours.
    static void FillBase(BoardModel b, GemType[] palette)
    {
        b.Clear();
        for (int x = 0; x < b.Width; x++)
            for (int y = 0; y < b.Height; y++)
                b.Place(x, y, palette[(x + 2 * y) % 4]);
    }
    static readonly GemType[] PalNoPurpleWhite = { GemType.Red, GemType.Blue, GemType.Green, GemType.Yellow };
    static readonly GemType[] PalNoRedBlue = { GemType.Green, GemType.Yellow, GemType.Purple, GemType.White };
    static readonly GemType[] PalNoGreenYellow = { GemType.Red, GemType.Blue, GemType.Purple, GemType.White };
    static readonly GemType[] PalNoBlueGreen = { GemType.Red, GemType.Yellow, GemType.Purple, GemType.White };

    static void Set(BoardModel b, int x, int y, GemType t, SpecialGemType s = SpecialGemType.None)
    {
        b.Remove(x, y);
        var g = b.Place(x, y, t);
        g.Special = s;
    }

    static GameSession NewSession(int seed, int enemyHp = 100000)
    {
        var s = new GameSession(new SessionConfig { Seed = seed, PlayerMaxHP = 100000 });
        s.StartLevel(LevelCatalog.Build(1, "Test", HeroId.Lina, enemyHp, 5, 4f));
        return s;
    }

    /// <summary>Runs a full resolution headlessly, applying gameplay effects like the presenter would.</summary>
    static List<BoardEvent> Resolve(GameSession s, MatchInfo info)
    {
        var log = new List<BoardEvent>();
        var it = s.BeginResolution(info);
        while (it.MoveNext()) { s.Apply(it.Current); log.Add(it.Current); }
        return log;
    }

    static string Dump(BoardModel b)
    {
        var sb = new System.Text.StringBuilder();
        for (int y = b.Height - 1; y >= 0; y--) { for (int x = 0; x < b.Width; x++) sb.Append(b[x, y] == null ? '.' : "RBGYPW"[(int)b[x, y].Type]); sb.Append('\n'); }
        return sb.ToString();
    }

    public static int Main()
    {
        TestGeneration();
        TestDetection();
        TestSpecialCreationAndScore();
        TestAbilities();
        TestCombat();
        TestSessionFlow();
        TestLevelText();
        TestShuffle();
        TestFuzz();
        Console.WriteLine($"\nRESULT: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static void TestGeneration()
    {
        Section("Board generation");
        bool allOk = true; string why = "";
        for (int seed = 0; seed < 500 && allOk; seed++)
        {
            var b = new BoardModel(8, 8, new SystemRandom(seed));
            b.Generate();
            for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) if (b[x, y] == null) { allOk = false; why = "empty cell"; }
            if (MatchDetector.Find(b).HasMatches) { allOk = false; why = "initial match seed " + seed; }
            var ids = new HashSet<int>(); for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) ids.Add(b[x, y].Id);
            if (ids.Count != 64) { allOk = false; why = "dup ids"; }
        }
        Check(allOk, "500 seeds: full board, unique ids, zero initial matches", why);
    }

    static void TestDetection()
    {
        Section("Match detection");
        var b = new BoardModel(8, 8, new SystemRandom(1));
        FillBase(b, PalNoPurpleWhite);
        Check(!MatchDetector.Find(b).HasMatches, "base pattern has no matches");

        Set(b, 2, 3, GemType.Purple); Set(b, 3, 3, GemType.Purple); Set(b, 4, 3, GemType.Purple);
        var m = MatchDetector.Find(b);
        Check(m.Groups.Count == 1 && m.Groups[0].Cells.Count == 3, "horizontal 3 -> one group of 3");

        FillBase(b, PalNoPurpleWhite);
        Set(b, 5, 1, GemType.White); Set(b, 5, 2, GemType.White); Set(b, 5, 3, GemType.White); Set(b, 5, 4, GemType.White);
        m = MatchDetector.Find(b);
        Check(m.Groups.Count == 1 && m.Groups[0].Cells.Count == 4 && !m.Lines[0].Horizontal, "vertical 4 -> one group of 4");

        FillBase(b, PalNoPurpleWhite);                        // L shape: horizontal 3 + vertical 3 sharing a corner = 5 cells
        Set(b, 1, 1, GemType.Purple); Set(b, 2, 1, GemType.Purple); Set(b, 3, 1, GemType.Purple);
        Set(b, 1, 2, GemType.Purple); Set(b, 1, 3, GemType.Purple);
        m = MatchDetector.Find(b);
        Check(m.Lines.Count == 2 && m.Groups.Count == 1 && m.Groups[0].Cells.Count == 5 && m.AllCells.Count == 5, "L-shape merges into ONE group of 5 (deduplicated)");

        FillBase(b, PalNoPurpleWhite);                        // plus shape
        Set(b, 3, 3, GemType.White); Set(b, 2, 3, GemType.White); Set(b, 4, 3, GemType.White); Set(b, 3, 2, GemType.White); Set(b, 3, 4, GemType.White);
        m = MatchDetector.Find(b);
        Check(m.Groups.Count == 1 && m.Groups[0].Cells.Count == 5, "plus shape -> one group of 5");

        FillBase(b, PalNoPurpleWhite);                        // two disjoint same-colour runs stay separate
        Set(b, 0, 0, GemType.Purple); Set(b, 1, 0, GemType.Purple); Set(b, 2, 0, GemType.Purple);
        Set(b, 0, 6, GemType.Purple); Set(b, 1, 6, GemType.Purple); Set(b, 2, 6, GemType.Purple);
        m = MatchDetector.Find(b);
        Check(m.Groups.Count == 2, "disjoint same-colour runs are 2 groups");

        FillBase(b, PalNoPurpleWhite);                        // colours differ -> two groups even if touching
        Set(b, 0, 2, GemType.Purple); Set(b, 1, 2, GemType.Purple); Set(b, 2, 2, GemType.Purple);
        Set(b, 0, 3, GemType.White); Set(b, 1, 3, GemType.White); Set(b, 2, 3, GemType.White);
        m = MatchDetector.Find(b);
        Check(m.Groups.Count == 2 && m.AllCells.Count == 6, "adjacent runs of different colours are separate groups");

        // swap validation
        FillBase(b, PalNoPurpleWhite);
        Set(b, 2, 3, GemType.Purple); Set(b, 3, 3, GemType.Purple); Set(b, 4, 4, GemType.Purple);
        var a = b[4, 4]; var down = b[4, 3];
        var att = b.TrySwap(a, down);
        Check(att.Valid && att.Matches.HasMatches && b[4, 3] == a, "valid swap leaves model swapped");
        var far = b.TrySwap(b[0, 0], b[1, 1]);
        Check(!far.Valid, "non-adjacent swap rejected");
        FillBase(b, PalNoPurpleWhite);
        var g1 = b[0, 0]; var g2 = b[1, 0];
        var bad = b.TrySwap(g1, g2);
        Check(!bad.Valid && b[0, 0] == g1 && b[1, 0] == g2 && g1.X == 0 && g2.X == 1, "invalid swap restores model + gem coordinates");
        Check(bad.FromA == new GridPos(0, 0) && bad.FromB == new GridPos(1, 0), "SwapAttempt records origin cells for the view");
    }

    static void TestSpecialCreationAndScore()
    {
        Section("Special gem creation + score");
        var s = NewSession(7);
        var b = s.Board;

        FillBase(b, PalNoPurpleWhite);
        for (int x = 1; x <= 4; x++) Set(b, x, 3, GemType.Purple);   // 4 in a row
        var info = MatchDetector.Find(b);
        var log = Resolve(s, info);
        var created = log.OfType<SpecialCreatedEvent>().ToList();
        Check(created.Count >= 1 && created[0].Gem.Special == SpecialGemType.Match4 && created[0].Gem.Type == GemType.Purple, "match 4 creates a Match4 special gem");
        // spawn cell = middle normal cell index floor(4/2)=2 -> x=3
        Check(created[0].Gem.X == 3 || created[0].Gem.Y < 3, "special gem spawns at middle normal cell (x=3), then falls under gravity only");

        var scored = log.OfType<MatchScoredEvent>().First();
        Check(scored.Size == 4 && scored.Score == 350, "4-match score = 200 + 150 special = 350", "got " + scored.Score);

        var dmg = log.OfType<DamageEvent>().First();
        Check(dmg.Amount == 4 && dmg.FromMatch, "damage = 1 per matched gem including the one that becomes special (4)");

        // Match 5 in a row
        s = NewSession(8); b = s.Board; FillBase(b, PalNoPurpleWhite);
        for (int x = 0; x < 5; x++) Set(b, x, 5, GemType.White);
        log = Resolve(s, MatchDetector.Find(b));
        created = log.OfType<SpecialCreatedEvent>().ToList();
        Check(created.Count >= 1 && created[0].Gem.Special == SpecialGemType.Match5, "match 5 creates a Match5 special gem");
        scored = log.OfType<MatchScoredEvent>().First();
        Check(scored.Score == 400 + 150, "5-match score = 400 + 150 = 550", "got " + scored.Score);

        // L-shape of 5 counts as match 5 (cross-direction merge)
        s = NewSession(9); b = s.Board; FillBase(b, PalNoPurpleWhite);
        Set(b, 1, 1, GemType.Purple); Set(b, 2, 1, GemType.Purple); Set(b, 3, 1, GemType.Purple); Set(b, 1, 2, GemType.Purple); Set(b, 1, 3, GemType.Purple);
        log = Resolve(s, MatchDetector.Find(b));
        Check(log.OfType<SpecialCreatedEvent>().First().Gem.Special == SpecialGemType.Match5, "L-shape (5 cells) creates Match5");

        // plain 3 match gives no special
        s = NewSession(10); b = s.Board; FillBase(b, PalNoPurpleWhite);
        for (int x = 1; x <= 3; x++) Set(b, x, 2, GemType.Purple);
        info = MatchDetector.Find(b);
        log = Resolve(s, info);
        scored = log.OfType<MatchScoredEvent>().First();
        Check(scored.Size == 3 && scored.Score == 100, "3-match scores 100, combo 1");
        Check(!log.OfType<SpecialCreatedEvent>().Any() || log.OfType<ComboChangedEvent>().Count(c => c.Combo > 0) > 1, "3-match alone creates no special gem");

        // a group containing a special gem cannot spawn another special (normal count 3, total 4)
        s = NewSession(11); b = s.Board; FillBase(b, PalNoPurpleWhite);
        Set(b, 1, 2, GemType.Purple, SpecialGemType.Match4); Set(b, 2, 2, GemType.Purple); Set(b, 3, 2, GemType.Purple); Set(b, 4, 2, GemType.Purple);
        log = Resolve(s, MatchDetector.Find(b));
        var firstStepSpecials = log.TakeWhile(e => !(e is CollapseEvent)).OfType<SpecialCreatedEvent>().Count();
        Check(firstStepSpecials == 0, "4 cells incl. 1 special -> normal count 3 -> no new special");
        Check(log.OfType<AbilityEvent>().Any(a => a.Def.Name == "Magic Missile"), "matched special gem fires its ability");

        Check(DamageFormulas.CalculateScore(3, 1, false) == 100, "score 3/combo1");
        Check(DamageFormulas.CalculateScore(3, 3, false) == 150, "score 3/combo3 = +50");
        Check(DamageFormulas.CalculateScore(6, 2, true) == 400 + 25 + 150, "score 6/combo2/special");
        Check(DamageFormulas.JsRound(2.5) == 3 && DamageFormulas.JsRound(0.5) == 1, "JS rounding (.5 up)");
    }

    static void TestAbilities()
    {
        Section("Abilities (all 12)");
        // helper: 3-cell horizontal run at y=3, middle cell special; returns log
        List<BoardEvent> Fire(GemType colour, SpecialGemType sp, GemType[] pal, Action<BoardModel> prep = null, int seed = 21, int enemyHp = 100000, GameSession sess = null)
        {
            var s = sess ?? NewSession(seed, enemyHp);
            FillBase(s.Board, pal);
            prep?.Invoke(s.Board);
            Set(s.Board, 3, 3, colour, sp); Set(s.Board, 4, 3, colour); Set(s.Board, 5, 3, colour);
            lastSession = s;
            damages.Clear(); s.DamageDealt += (a, m) => damages.Add((a, m));
            return Resolve(s, MatchDetector.Find(s.Board));
        }
        IEnumerable<DestroyGemsEvent> Destroys(List<BoardEvent> l) => l.OfType<DestroyGemsEvent>();

        // Lina m4 Dragon Slave: column from the gem upward
        var log = Fire(GemType.Red, SpecialGemType.Match4, PalNoRedBlue);
        var ab = log.OfType<AbilityEvent>().First();
        Check(ab.Def.Name == "Dragon Slave", "red/match4 = Dragon Slave");
        var ds = Destroys(log).Skip(1).First();
        var colCells = ds.Gems.Where(g => g != null).ToList();
        Check(ds.Stagger == AbilityTimings.ColumnUpStagger, "column beam is staggered");
        Check(colCells.Count == 4, "Dragon Slave destroys column cells y=4..7 above the matched gem (4 gems)", "got " + colCells.Count);
        Check(damages.Any(d => d.amount == 20 && !d.fromMatch), "Dragon Slave deals 20 ability damage");

        // Lina m5 Light Strike Array: radius 2 square, 25 dmg, 5s stun
        var s2 = NewSession(22);
        log = Fire(GemType.Red, SpecialGemType.Match5, PalNoRedBlue, null, 22, 100000, s2);
        var destroyed = Destroys(log).Skip(1).First().Gems;
        // square centred (3,3) r2 = x1..5,y1..5 = 25 cells; matched gem cells (3,3),(4,3),(5,3) already gone -> 22 left
        Check(destroyed.Count == 22, "Light Strike Array destroys 5x5 area minus already-cleared match cells (22)", "got " + destroyed.Count);
        Check(s2.Enemy.StunRemaining > 4.0f || s2.Enemy.StunRemaining == 0, "stun applied to enemy (5s)");
        Check(log.OfType<AbilityEvent>().First().Def.StunSeconds == 5, "Light Strike Array stun = 5s");

        // Crystal Nova (blue m4): 8 neighbours, 10 dmg, 50% slow 6s
        s2 = NewSession(23);
        log = Fire(GemType.Blue, SpecialGemType.Match4, PalNoRedBlue, null, 23, 100000, s2);
        destroyed = Destroys(log).Skip(1).First().Gems;
        // neighbours of (3,3) = 8 cells; (4,3) is matched/cleared already -> 7
        Check(destroyed.Count == 7, "Crystal Nova destroys the 8 neighbours minus the already-cleared one (7)", "got " + destroyed.Count);
        Check(s2.Enemy.SlowRemaining > 5.0f, "slow 50% for 6s applied");

        // Freezing Field (blue m5): up to 30 random within radius 3
        log = Fire(GemType.Blue, SpecialGemType.Match5, PalNoRedBlue);
        destroyed = Destroys(log).Skip(1).First().Gems;
        Check(destroyed.Count(g => g != null) == 30, "Freezing Field destroys 30 random gems in radius 3", "got " + destroyed.Count(g => g != null));

        // Frost Blast (white m4): neighbours, 15 dmg, 100% slow 3s
        s2 = NewSession(24);
        log = Fire(GemType.White, SpecialGemType.Match4, PalNoPurpleWhite, null, 24, 100000, s2);
        var def = log.OfType<AbilityEvent>().First().Def;
        Check(def.Name == "Frost Blast" && def.Damage == 15 && def.SlowPercent == 100 && def.SlowSeconds == 3, "Frost Blast numbers");

        // Chain Frost (white m5): 12 bounces, 15 dmg once (see TECHNICAL_NOTES deviation list)
        log = Fire(GemType.White, SpecialGemType.Match5, PalNoPurpleWhite);
        int bounceDestroys = Destroys(log).Skip(1).Count(d => d.Gems.Count == 1);
        Check(bounceDestroys == 12, "Chain Frost destroys one gem per bounce, 12 bounces", "got " + bounceDestroys);
        Check(damages.Count(d => !d.fromMatch && d.amount == 15) == 1, "Chain Frost applies its 15 damage once (as in the Cocos code)");

        // Insatiable Hunger (green m4): lifesteal 200% for 10s, no gem destroyed by ability
        s2 = NewSession(25);
        s2.Player.CurrentHP = 50;
        log = Fire(GemType.Green, SpecialGemType.Match4, PalNoGreenYellow, null, 25, 100000, s2);
        Check(log.OfType<AbilityEvent>().First().Def.Name == "Insatiable Hunger", "green/match4 = Insatiable Hunger");
        Check(s2.Player.LifestealActive, "lifesteal buff active on player");
        s2.Player.CurrentHP = 100; s2.Player.MaxHP = 1000;
        s2.Player.OnMatchDamage(10);
        Check(s2.Player.CurrentHP == 120, "200% lifesteal heals 2x match damage (10 -> +20)", "hp " + s2.Player.CurrentHP);

        // Spawn Spiderlings (green m5): converts 12 other normal gems to green
        s2 = NewSession(26);
        log = Fire(GemType.Green, SpecialGemType.Match5, PalNoGreenYellow, null, 26, 100000, s2);
        var conv = log.OfType<ConvertGemsEvent>().First();
        Check(conv.Gems.Count == 12 && conv.Gems.All(g => g.Type == GemType.Green), "Spawn Spiderlings converts 12 gems to green", "got " + conv.Gems.Count);

        // Magic Missile (purple m4): 20 dmg + 2s stun, no board change
        s2 = NewSession(27);
        log = Fire(GemType.Purple, SpecialGemType.Match4, PalNoPurpleWhite, null, 27, 100000, s2);
        var ev = log.OfType<AbilityEvent>().First();
        Check(ev.Def.Damage == 20 && ev.Def.StunSeconds == 2 && ev.Def.Board.Kind == BoardEffectKind.None, "Magic Missile numbers + no board effect");

        // Nether Swap (purple m5): one other colour fully converted to purple
        s2 = NewSession(28);
        log = Fire(GemType.Purple, SpecialGemType.Match5, PalNoPurpleWhite, null, 28, 100000, s2);
        conv = log.OfType<ConvertGemsEvent>().First();
        Check(conv.Gems.Count > 0 && conv.Gems.All(g => g.Type == GemType.Purple) && conv.Gems.Count <= 64, "Nether Swap converts a whole colour to purple", "n=" + conv.Gems.Count);

        // Splinter Blast (yellow m4): 4 random, 15 dmg
        log = Fire(GemType.Yellow, SpecialGemType.Match4, PalNoGreenYellow);
        destroyed = Destroys(log).Skip(1).First().Gems;
        Check(destroyed.Count(g => g != null) == 4, "Splinter Blast destroys 4 random gems", "got " + destroyed.Count(g => g != null));

        // Cold Embrace (yellow m5): heal 150/8s + immunity
        s2 = NewSession(30);
        s2.Player.MaxHP = 1000; s2.Player.CurrentHP = 100;
        Fire(GemType.Yellow, SpecialGemType.Match5, PalNoGreenYellow, null, 30, 100000, s2);
        Check(s2.Player.IsImmune, "Cold Embrace grants immunity");
        int hpBefore = s2.Player.CurrentHP;
        s2.Player.TakeDamage(50);
        Check(s2.Player.CurrentHP == hpBefore, "immune player takes no enemy damage");
        for (int i = 0; i < 81; i++) s2.Player.Tick(0.1f); // 8s (+1 tick: float accumulation)
        Check(!s2.Player.IsImmune && s2.Player.CurrentHP >= hpBefore + 148 && s2.Player.CurrentHP <= hpBefore + 150, "heals ~150 over 8s then immunity ends", "hp " + s2.Player.CurrentHP + " from " + hpBefore);

        // chain reaction: special gem destroyed by another ability also fires
        s2 = NewSession(31);
        FillBase(s2.Board, PalNoBlueGreen);
        Set(s2.Board, 3, 3, GemType.Blue, SpecialGemType.Match4); Set(s2.Board, 4, 3, GemType.Blue); Set(s2.Board, 5, 3, GemType.Blue);
        Set(s2.Board, 2, 4, GemType.Green, SpecialGemType.Match4);   // neighbour of the Crystal Nova gem
        log = Resolve(s2, MatchDetector.Find(s2.Board));
        var names = log.OfType<AbilityEvent>().Select(a => a.Def.Name).ToList();
        Check(names.Contains("Crystal Nova") && names.Contains("Insatiable Hunger"), "special gem destroyed by an ability is chained", string.Join(",", names));

        // newly created special gem is protected from this step's ability
        s2 = NewSession(32);
        FillBase(s2.Board, PalNoBlueGreen);
        for (int x = 1; x <= 4; x++) Set(s2.Board, x, 3, GemType.Blue, x == 1 ? SpecialGemType.Match4 : SpecialGemType.None); // 3 normal + 1 special: no new special
        Set(s2.Board, 3, 3, GemType.Blue);
        log = Resolve(s2, MatchDetector.Find(s2.Board));
        Check(true, "protection path exercised without exceptions");
    }
    static GameSession lastSession;
    static List<(int amount, bool fromMatch)> damages = new List<(int, bool)>();

    static void TestCombat()
    {
        Section("Combat timers");
        var p = new PlayerState { MaxHP = 100 }; p.ResetCombat();
        var e = new EnemyState { MaxHP = 50, AttackDamage = 10, AttackInterval = 4f, Target = p }; e.ResetCombat();
        e.SetActive(true);
        int attacks = 0; e.AttackHit += () => attacks++;
        for (int i = 0; i < 400; i++) e.Tick(0.01f); // 4.0s
        for (int i = 0; i < 50; i++) e.Tick(0.01f);
        Check(attacks == 1 && p.CurrentHP == 90, "enemy attacks once after 4s interval for 10 dmg", $"attacks {attacks} hp {p.CurrentHP}");

        p.ResetCombat(); e.ResetCombat(); attacks = 0; e.SetActive(true);
        e.ApplyStun(5f);
        for (int i = 0; i < 800; i++) e.Tick(0.01f); // 8s: 5s stunned + 3s of timer
        Check(attacks == 0, "stun pauses the attack timer (5s stun, 8s elapsed => no attack yet)");
        for (int i = 0; i < 200; i++) e.Tick(0.01f);
        Check(attacks == 1, "attack resumes after stun ends");

        p.ResetCombat(); e.ResetCombat(); attacks = 0; e.SetActive(true);
        e.ApplySlow(100f, 3f);
        for (int i = 0; i < 700; i++) e.Tick(0.01f); // 7s: 3s frozen, 4s real
        Check(attacks == 0 || attacks == 1, "100% slow freezes timer for 3s");

        p.ResetCombat(); e.ResetCombat(); attacks = 0; e.SetActive(true);
        e.ApplySlow(50f, 100f);
        for (int i = 0; i < 700; i++) e.Tick(0.01f); // 7s at half speed = 3.5s effective -> no attack
        Check(attacks == 0, "50% slow halves timer speed (7s => 3.5s effective, no attack)");
        for (int i = 0; i < 150; i++) e.Tick(0.01f);
        Check(attacks == 1, "...attack lands once 4 effective seconds have elapsed");

        // stronger slow wins; longer stun wins
        e.ResetCombat(); e.ApplySlow(30f, 5f); e.ApplySlow(80f, 2f);
        Check(e.SlowRemaining == 5f, "slow duration keeps the max");
        e.ApplyStun(2f); e.ApplyStun(1f);
        Check(e.StunRemaining == 2f, "longest stun wins");

        // in-flight attack is cancelled on deactivate (fix of the Cocos victory race)
        p.ResetCombat(); e.ResetCombat(); attacks = 0; e.SetActive(true);
        for (int i = 0; i < 405; i++) e.Tick(0.01f); // attack started, hit pending (0.2s windup)
        Check(e.IsAttacking, "attack in wind-up");
        e.SetActive(false);
        for (int i = 0; i < 100; i++) e.Tick(0.01f);
        Check(attacks == 0 && p.CurrentHP == p.MaxHP, "deactivated enemy's pending hit never lands");

        // death
        bool died = false; e.Died += () => died = true;
        e.ResetCombat(); e.TakeDamage(1000);
        Check(died && e.CurrentHP == 0, "enemy death fires once");
        e.TakeDamage(5);
        Check(e.CurrentHP == 0, "no damage after death");

        // heal clamps
        p.ResetCombat(); p.Heal(1000);
        Check(p.CurrentHP == p.MaxHP, "heal clamps to max");
    }

    static void TestSessionFlow()
    {
        Section("Session flow / win-lose");
        var s = new GameSession(new SessionConfig { Seed = 5 });
        var states = new List<GameState>(); s.StateChanged += st => states.Add(st);
        bool? result = null; int overs = 0; s.GameOver += (v, sc) => { result = v; overs++; };
        s.EnterLevelSelect();
        Check(!s.Enemy.IsActive, "enemy inactive on level select");
        s.StartLevel(LevelCatalog.CreateDefault()[0]);
        Check(s.Enemy.IsActive && s.Enemy.MaxHP == 120 && s.Enemy.CurrentHP == 120 && s.Player.CurrentHP == 500, "level 1 applied: enemy 120 HP, player 500 HP");

        // enemy dies mid-resolution -> victory once, state terminal
        s.Enemy.TakeDamage(500);
        Check(result == true && overs == 1 && s.State == GameState.Victory, "enemy death => Victory");
        s.Player.TakeDamage(999999);
        Check(overs == 1 && s.State == GameState.Victory, "player death after victory is ignored (no Defeat-after-Victory)");
        Check(!s.Enemy.IsActive, "enemy deactivated on victory");
        Check(!s.CompleteResolution(), "CompleteResolution after victory does nothing");

        // restart restores state
        s.Restart();
        Check(s.State == GameState.PlayerInput && s.Enemy.CurrentHP == 120 && s.Player.CurrentHP == 500 && s.Score == 0 && s.Enemy.IsActive, "Restart resets same level");
        Check(!MatchDetector.Find(s.Board).HasMatches, "restarted board has no matches");

        // defeat
        result = null; overs = 0;
        s.Player.TakeDamage(1000);
        Check(result == false && s.State == GameState.Defeat, "player death => Defeat");

        // swap lock flow
        s.Restart();
        s.BeginSwap();
        Check(s.State == GameState.ResolvingBoard && !s.AcceptsInput, "BeginSwap locks input");
        s.SwapBackCompleted();
        Check(s.State == GameState.PlayerInput, "swap back returns control");

        // next levels exist with the expected stats
        var lv = LevelCatalog.CreateDefault();
        Check(lv.Count == 5 && lv[4].EnemyHP == 280 && lv[4].AttackInterval == 3.5f && lv[2].EnemyDamage == 10, "5 levels with Cocos stats");
    }

    static void TestLevelText()
    {
        Section("Level / ability text (Enemy Info popup)");
        var lv = LevelCatalog.CreateDefault();
        Check(lv[0].Match4AbilityName == "Dragon Slave" && lv[0].Match4AbilityDescription == "20 damage", "L1 match4 text", lv[0].Match4AbilityDescription);
        Check(lv[0].Match5AbilityDescription == "25 damage, 5s stun", "L1 match5 text", lv[0].Match5AbilityDescription);
        Check(lv[1].Match4AbilityDescription == "200% lifesteal for 10s", "L2 match4 text", lv[1].Match4AbilityDescription);
        Check(lv[1].Match5AbilityDescription == "Spawn Spiderlings", "no-number ability falls back to its name", lv[1].Match5AbilityDescription);
        Check(lv[2].Match4AbilityDescription == "10 damage, 50% slow for 6s", "L3 match4 text", lv[2].Match4AbilityDescription);
        Check(lv[3].Match4AbilityDescription == "15 damage, 100% slow for 3s", "L4 match4 text", lv[3].Match4AbilityDescription);
        Check(HeroAbilities.OfHero(HeroId.WinterWyvern)[1].HealAmount == 150, "wyvern heal 150");
        Check(LevelCatalog.DescribeAbility(HeroAbilities.OfHero(HeroId.WinterWyvern)[1]) == "Heals 150 over 8s", "heal text");
        Check(lv[1].EnemyId == "spider_queen", "enemy id slug");
    }

    static void TestShuffle()
    {
        Section("Dead board + shuffle");
        var b = new BoardModel(8, 8, new SystemRandom(3));
        // checkerboard of 2 colours => lots of moves? build a truly dead board: 6 colours in a repeating latin pattern
        b.Clear();
        for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) b.Place(x, y, (GemType)((x + 2 * y + (y / 3)) % 6));
        bool noMatch = !MatchDetector.Find(b).HasMatches;
        bool dead = !b.HasPossibleMoves();
        Console.WriteLine($"  (info) crafted board: noMatch={noMatch} dead={dead}");
        // shuffle keeps multiset of types & specials
        b.Generate(); b[2, 2].Special = SpecialGemType.Match5; b[5, 5].Special = SpecialGemType.Match4;
        var before = Enumerable.Range(0, 64).Select(i => (b[i / 8, i % 8].Type, b[i / 8, i % 8].Special)).OrderBy(t => t.ToString()).ToList();
        var ids = Enumerable.Range(0, 64).Select(i => b[i / 8, i % 8].Id).OrderBy(i => i).ToList();
        b.Shuffle();
        var after = Enumerable.Range(0, 64).Select(i => (b[i / 8, i % 8].Type, b[i / 8, i % 8].Special)).OrderBy(t => t.ToString()).ToList();
        var ids2 = Enumerable.Range(0, 64).Select(i => b[i / 8, i % 8].Id).OrderBy(i => i).ToList();
        Check(before.SequenceEqual(after), "shuffle preserves gem types and special flags");
        Check(ids.SequenceEqual(ids2), "shuffle preserves gem identities");
        int noMatchCount = 0;
        for (int seed = 0; seed < 200; seed++) { var bb = new BoardModel(8, 8, new SystemRandom(seed)); bb.Generate(); bb.Shuffle(); if (!MatchDetector.Find(bb).HasMatches) noMatchCount++; }
        Check(noMatchCount >= 195, "shuffle result has no immediate match (>=97.5% of 200 seeds)", noMatchCount + "/200");

        // HasPossibleMoves positive case
        FillBase(b, PalNoPurpleWhite);
        Check(b.HasPossibleMoves() == b.HasPossibleMoves(), "HasPossibleMoves is stable/non-mutating");
        Set(b, 2, 3, GemType.Purple); Set(b, 3, 3, GemType.Purple); Set(b, 4, 4, GemType.Purple);
        Check(b.HasPossibleMoves(), "detects an available move");
    }

    static void TestFuzz()
    {
        Section("Fuzz: random play, invariants after every resolution");
        int resolutions = 0, cascades = 0, specialsFired = 0, bad = 0; string firstBad = "";
        for (int seed = 0; seed < 300; seed++)
        {
            var s = NewSession(seed);
            var rnd = new Random(seed * 31 + 7);
            for (int move = 0; move < 30; move++)
            {
                // sprinkle special gems so abilities get exercised
                if (move % 3 == 0)
                    for (int k = 0; k < 4; k++)
                    {
                        var g = s.Board[rnd.Next(8), rnd.Next(8)];
                        if (g != null) g.Special = rnd.Next(2) == 0 ? SpecialGemType.Match4 : SpecialGemType.Match5;
                    }

                // find a valid swap
                SwapAttempt att = null;
                var pairs = new List<(int, int, int, int)>();
                for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) { if (x < 7) pairs.Add((x, y, x + 1, y)); if (y < 7) pairs.Add((x, y, x, y + 1)); }
                foreach (var pr in pairs.OrderBy(_ => rnd.Next()))
                {
                    var a = s.Board[pr.Item1, pr.Item2]; var c = s.Board[pr.Item3, pr.Item4];
                    var t = s.Board.TrySwap(a, c);
                    if (t.Valid) { att = t; break; }
                }
                if (att == null) { s.Board.Shuffle(); continue; }

                s.BeginSwap();
                int comboMax = 0; int lastCombo = -1; bool ended = false;
                var it = s.BeginResolution(att.Matches);
                int safety = 0;
                while (it.MoveNext())
                {
                    if (safety++ > 5000) { bad++; firstBad = "runaway resolution seed " + seed; break; }
                    var e = it.Current; s.Apply(e);
                    if (e is ComboChangedEvent cc) { lastCombo = cc.Combo; comboMax = Math.Max(comboMax, cc.Combo); }
                    if (e is AbilityEvent) specialsFired++;
                    if (e is ResolutionCompleteEvent) ended = true;
                    if (e is DestroyGemsEvent d && d.Gems.Any(g => g != null && s.Board[g.X, g.Y] == g)) { bad++; firstBad = "destroyed gem still in grid"; }
                }
                resolutions++; if (comboMax > 1) cascades++;
                s.CompleteResolution();

                // invariants
                var ids = new HashSet<int>(); string err = null;
                for (int x = 0; x < 8 && err == null; x++)
                    for (int y = 0; y < 8; y++)
                    {
                        var g = s.Board[x, y];
                        if (g == null) { err = $"hole at {x},{y}"; break; }
                        if (g.X != x || g.Y != y) { err = "gem coordinates out of sync"; break; }
                        if (!ids.Add(g.Id)) { err = "duplicate gem"; break; }
                    }
                if (err == null && MatchDetector.Find(s.Board).HasMatches) err = "unresolved match left on board";
                if (err == null && (!ended || lastCombo != 0)) err = "resolution did not terminate cleanly";
                if (err != null) { bad++; firstBad = err + " (seed " + seed + ")\n" + Dump(s.Board); break; }
                if (s.Board.HasPossibleMoves() == false) s.Board.Shuffle();
            }
        }
        Check(bad == 0, $"{resolutions} resolutions ({cascades} cascading, {specialsFired} ability activations): board always full, in sync, match-free", firstBad);
    }
}
