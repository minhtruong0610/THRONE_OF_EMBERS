using System.Collections.Generic;

namespace DragonChess.Core
{
    /// <summary>
    /// Events yielded by <see cref="ResolutionEngine"/>. The model has ALREADY been mutated when an event
    /// is yielded; the presentation layer plays the matching animation and then asks for the next event.
    /// That keeps gameplay rules independent of animation timing.
    /// </summary>
    public abstract class BoardEvent { }

    public sealed class ComboChangedEvent : BoardEvent
    {
        public readonly int Combo;
        public ComboChangedEvent(int combo) { Combo = combo; }
    }

    /// <summary>Matched gems pulse before being destroyed. The presenter waits <see cref="Duration"/> seconds.</summary>
    public sealed class HighlightEvent : BoardEvent
    {
        public readonly List<GemData> Gems;
        public readonly float Duration;
        public HighlightEvent(List<GemData> gems, float duration) { Gems = gems; Duration = duration; }
    }

    /// <summary>"Match / 4-Match / 5-Match" score popup, centred on a matched group (cell-space centroid).</summary>
    public sealed class MatchScoredEvent : BoardEvent
    {
        public readonly int Size;
        public readonly int Score;
        public readonly float CenterX;
        public readonly float CenterY;
        public MatchScoredEvent(int size, int score, float cx, float cy) { Size = size; Score = score; CenterX = cx; CenterY = cy; }
    }

    public sealed class DamageEvent : BoardEvent
    {
        public readonly int Amount;
        /// <summary>True = plain match damage (lifesteal applies); false = ability damage.</summary>
        public readonly bool FromMatch;
        public DamageEvent(int amount, bool fromMatch) { Amount = amount; FromMatch = fromMatch; }
    }

    public sealed class ScoreEvent : BoardEvent
    {
        public readonly int Amount;
        public ScoreEvent(int amount) { Amount = amount; }
    }

    /// <summary>
    /// Gems removed from the model. <see cref="Stagger"/> &gt; 0 means "start each destroy animation that many seconds
    /// after the previous one" (beams/showers). Null entries are skipped steps that still consume a stagger slot.
    /// </summary>
    public sealed class DestroyGemsEvent : BoardEvent
    {
        public readonly List<GemData> Gems;
        public readonly float Stagger;
        public DestroyGemsEvent(List<GemData> gems, float stagger) { Gems = gems; Stagger = stagger; }
    }

    /// <summary>A surviving matched gem was promoted to a Match4/Match5 special gem.</summary>
    public sealed class SpecialCreatedEvent : BoardEvent
    {
        public readonly GemData Gem;
        public SpecialCreatedEvent(GemData gem) { Gem = gem; }
    }

    /// <summary>A special gem's ability fires. Combat consequences are applied by <see cref="GameSession"/>.</summary>
    public sealed class AbilityEvent : BoardEvent
    {
        public readonly AbilityDef Def;
        public readonly GemType GemType;
        public readonly SpecialGemType Special;
        public AbilityEvent(AbilityDef def, GemType gemType, SpecialGemType special) { Def = def; GemType = gemType; Special = special; }
    }

    /// <summary>Gems whose colour changed (Spawn Spiderlings / Nether Swap). Model already holds the new type.</summary>
    public sealed class ConvertGemsEvent : BoardEvent
    {
        public readonly List<GemData> Gems;
        public ConvertGemsEvent(List<GemData> gems) { Gems = gems; }
    }

    public readonly struct GemMove
    {
        public readonly GemData Gem;
        public readonly int FromY;
        public readonly int ToY;
        public GemMove(GemData gem, int fromY, int toY) { Gem = gem; FromY = fromY; ToY = toY; }
    }

    public readonly struct GemSpawn
    {
        public readonly GemData Gem;
        /// <summary>Order in which this gem was spawned within its column (0 = lowest); drives the drop-in offset.</summary>
        public readonly int Index;
        public GemSpawn(GemData gem, int index) { Gem = gem; Index = index; }
    }

    public sealed class CollapseEvent : BoardEvent
    {
        public readonly List<GemMove> Moves = new List<GemMove>();
        public readonly List<GemSpawn> Spawns = new List<GemSpawn>();
    }

    public sealed class WaitEvent : BoardEvent
    {
        public readonly float Seconds;
        public WaitEvent(float seconds) { Seconds = seconds; }
    }

    public sealed class ResolutionCompleteEvent : BoardEvent { }

    /// <summary>Result of an attempted player swap. The model is already restored if <see cref="Valid"/> is false.</summary>
    public sealed class SwapAttempt
    {
        public readonly GemData A;
        public readonly GemData B;
        /// <summary>Cell A started in (and B ends in after the swap).</summary>
        public readonly GridPos FromA;
        /// <summary>Cell B started in (and A ends in after the swap).</summary>
        public readonly GridPos FromB;
        public readonly bool Valid;
        public readonly MatchInfo Matches;

        public SwapAttempt(GemData a, GemData b, GridPos fromA, GridPos fromB, bool valid, MatchInfo matches)
        {
            A = a; B = b; FromA = fromA; FromB = fromB; Valid = valid; Matches = matches;
        }
    }
}
