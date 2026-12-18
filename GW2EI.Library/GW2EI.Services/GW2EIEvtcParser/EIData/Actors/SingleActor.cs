using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using GW2EIEvtcParser.Extensions;
using GW2EIEvtcParser.ParsedData;
using GW2EIEvtcParser.ParserHelpers;
using static GW2EIEvtcParser.ParsedEvtcLog;
using static GW2EIEvtcParser.ParserHelper;
using static GW2EIEvtcParser.SkillIDs;

namespace GW2EIEvtcParser.EIData;

public abstract partial class SingleActor : Actor
{
    public new AgentItem AgentItem => base.AgentItem;
    public int UniqueID => AgentItem.UniqueID;
    public long LastAware => AgentItem.LastAware;
    public long FirstAware => AgentItem.FirstAware;
    public long HalfAware => AgentItem.HalfAware;
    public ushort InstID => AgentItem.EnglobingAgentItem.InstID;

    public AgentItem EnglobingAgentItem => AgentItem.EnglobingAgentItem;
    public string Account { get; protected set; }
    public int Group { get; protected set; }

    // Helpers
    public readonly EXTSingleActorHealingHelper EXTHealing;
    public readonly EXTSingleActorBarrierHelper EXTBarrier;

    protected SingleActor(AgentItem agent) : base(agent)
    {
        Group = 51;
        Account = Character;
        EXTHealing = new EXTSingleActorHealingHelper(this);
        EXTBarrier = new EXTSingleActorBarrierHelper(this);
    }

    internal abstract void OverrideName(string name);

    public abstract string GetIcon(bool forceLowResolutionIfApplicable = false);

    #region AwareTimes
    public bool InAwareTimes(long time)
    {
        return AgentItem.InAwareTimes(time);
    }
    public bool InAwareTimes(long start, long end)
    {
        return AgentItem.InAwareTimes(start, end);
    }
    public bool InAwareTimes(SingleActor other)
    {
        return AgentItem.InAwareTimes(other);
    }
    public bool InAwareTimes(AgentItem other)
    {
        return AgentItem.InAwareTimes(other);
    }
    #endregion AwareTimes

    #region STATUS

    protected int Health = -2;

    public int GetHealth(CombatData combatData)
    {
        if (Health == -2)
        {
            Health = -1;
            IReadOnlyList<MaxHealthUpdateEvent> maxHpUpdates = combatData.GetMaxHealthUpdateEventsBySrc(EnglobingAgentItem);
            if (maxHpUpdates.Count != 0)
            {
                HealthDamageEvent? lastDamage = combatData.GetDamageTakenData(AgentItem).LastOrDefault(x => x.HealthDamage > 0);
                long timeCheck = HalfAware;
                if (lastDamage != null)
                {
                    timeCheck = Math.Max(timeCheck, Math.Max(FirstAware, lastDamage.Time - 5000));
                }
                MaxHealthUpdateEvent? hpEvent = maxHpUpdates.LastOrDefault(x => x.Time < timeCheck + ServerDelayConstant);
                Health = hpEvent != null ? hpEvent.MaxHealth : maxHpUpdates.Max(x => x.MaxHealth);
            }
        }
        return Health;
    }

    internal abstract void SetManualHealth(int health, IReadOnlyList<(int hpValue, double percent)>? hpDistribution = null);

    internal abstract void SetHealthBars(IReadOnlyList<(double maxPercent, double minPercent, int hpValue, bool active)> hpBars);

    public virtual IReadOnlyList<(int hpValue, double percent)>? GetHealthDistribution()
    {
        return null;
    }

    public virtual IReadOnlyList<(double maxPercent, double minPercent, int hpValue, bool active)>? GetHealthBars()
    {
        return null;
    }

    /// <summary>
    /// Return the health value at requested %
    /// </summary>
    public abstract int GetCurrentHealth(ParsedEvtcLog log, double currentHealthPercent);



    /// <summary>
    /// Return the health value at requested time
    /// </summary>
    public int GetCurrentHealth(ParsedEvtcLog log, long time)
    {
        var currentHPPercent = GetCurrentHealthPercent(log, time);
        return GetCurrentHealth(log, currentHPPercent);
    }

    /// <summary>
    /// Return the barrier value at requested %
    /// </summary>
    /// <param name="time">Time at which to check for barrier. Barrier scales of the current maximum health of the actor and maximum health can change dynamically</param>
    public abstract int GetCurrentBarrier(ParsedEvtcLog log, double currentBarrierPercent, long time);

    /// <summary>
    /// Return the barrier value at requested time
    /// </summary>
    /// <param name="time">Time at which to check for barrier. Barrier scales of the current maximum health of the actor and maximum health can change dynamically</param>
    public int GetCurrentBarrier(ParsedEvtcLog log, long time)
    {
        var currentBarrierPercent = GetCurrentBarrierPercent(log, time);
        return GetCurrentBarrier(log, currentBarrierPercent, time);
    }

    #endregion STATUS


    // Minions
    private List<Minions>? _minions;
    public IReadOnlyList<Minions> GetMinions(ParsedEvtcLog log)
    {
        if (_minions == null)
        {
            _minions = [];
            // npcs, species id based
            var combatMinion = log.AgentData.GetAgentByType(AgentItem.AgentType.StableSpecies).Where(x => AgentItem.IsMasterOfAtTime(x, FirstAware));
            var auxMinions = new Dictionary<long, Minions>();
            foreach (AgentItem agent in combatMinion)
            {
                long id = agent.ID;
                var singleActor = log.FindActor(agent);
                if (singleActor is NPC npc)
                {
                    if (auxMinions.TryGetValue(id, out var values))
                    {
                        values.AddMinion(npc);
                    }
                    else
                    {
                        auxMinions[id] = new Minions(this, npc);
                    }
                }
            }
            foreach (KeyValuePair<long, Minions> pair in auxMinions)
            {
                if (pair.Value.IsActive(log))
                {
                    _minions.Add(pair.Value);
                }
            }
            // gadget, string based
            var combatGadgetMinion = log.AgentData.GetAgentByType(AgentItem.AgentType.VolatileSpecies).Where(x => AgentItem.IsMasterOfAtTime(x, FirstAware));
            var auxGadgetMinions = new Dictionary<string, Minions>();
            foreach (AgentItem agent in combatGadgetMinion)
            {
                string id = agent.Name;
                var singleActor = log.FindActor(agent);
                if (singleActor is NPC npc)
                {
                    if (auxGadgetMinions.TryGetValue(id, out var values))
                    {
                        values.AddMinion(npc);
                    }
                    else
                    {
                        auxGadgetMinions[id] = new Minions(this, npc);
                    }
                }
            }
            foreach (KeyValuePair<string, Minions> pair in auxGadgetMinions)
            {
                if (pair.Value.IsActive(log))
                {
                    _minions.Add(pair.Value);
                }
            }
        }
        return _minions;
    }

    #region BUFFS

    internal virtual (Dictionary<long, BuffStatistics> Buffs, Dictionary<long, BuffStatistics> ActiveBuffs) ComputeBuffs(ParsedEvtcLog log, long start, long end, BuffEnum type)
    {
        return (type) switch
        {
            BuffEnum.Group or BuffEnum.OffGroup => ([], []),
            BuffEnum.Squad =>
                BuffStatistics.GetBuffsForPlayers(log.PlayerList.Where(p => p != this), log, this, start, end),
            _ => BuffStatistics.GetBuffsForSelf(log, this, start, end),
        };
    }

    internal virtual (Dictionary<long, BuffVolumeStatistics> Volumes, Dictionary<long, BuffVolumeStatistics> ActiveVolumes) ComputeBuffVolumes(ParsedEvtcLog log, long start, long end, BuffEnum type)
    {
        return (type) switch
        {
            BuffEnum.Group or BuffEnum.OffGroup => ([], []),
            BuffEnum.Squad =>
                BuffVolumeStatistics.GetBuffVolumesForPlayers(log.PlayerList.Where(p => p != this), log, this, start, end),
            _ => BuffVolumeStatistics.GetBuffVolumesForSelf(log, this, start, end),
        };
    }

    #endregion BUFFS

    #region COMBAT REPLAY

    private CombatReplay? CombatReplay;
    public bool HasPositions(ParsedEvtcLog log)
    {
        return GetCombatReplayNonPolledPositions(log).Count > 0;
    }

    public bool HasCombatReplayPositions(ParsedEvtcLog log)
    {
        return HasPositions(log) && GetCombatReplayPolledPositions(log).Count > 0;
    }


    public bool HasRotations(ParsedEvtcLog log)
    {
        return GetCombatReplayNonPolledRotations(log).Count > 0;
    }

    public bool HasCombatReplayRotations(ParsedEvtcLog log)
    {
        return HasRotations(log) && GetCombatReplayPolledRotations(log).Count > 0;
    }

    public IReadOnlyList<ParametricPoint3D> GetCombatReplayNonPolledPositions(ParsedEvtcLog log)
    {
        InitCombatReplay(log);
        return CombatReplay.Positions;
    }

    public IReadOnlyList<ParametricPoint3D> GetCombatReplayPolledPositions(ParsedEvtcLog log)
    {
        InitCombatReplay(log);
        return CombatReplay.PolledPositions;
    }
    private IReadOnlyList<ParametricPoint3D?>? CombatReplayActivePositions;
    /// <summary> Calculates a list of positions of the player which are null in places where the player is dead or disconnected. </summary>
    public IReadOnlyList<ParametricPoint3D?> GetCombatReplayActivePolledPositions(ParsedEvtcLog log)
    {
        if (CombatReplayActivePositions != null)
        {
            return CombatReplayActivePositions;
        }
        var (_, _, _, actives) = GetStatus(log);
        var positions = GetCombatReplayPolledPositions(log);
        var activePositions = new ParametricPoint3D?[positions.Count];
        bool canCR = HasCombatReplayPositions(log);
        int positionIndex = 0;
        for (int j = 0; j < actives.Count; j++)
        {
            var active = actives[j];
            for (; positionIndex < positions.Count; positionIndex++)
            {
                var cur = positions[positionIndex];
                if (!canCR)
                {
                    activePositions[positionIndex] = null;
                }
                else if (active.End < cur.Time)
                {
                    break;
                }
                else if (active.Start > cur.Time)
                {
                    activePositions[positionIndex] = null;
                }
                else
                {
                    activePositions[positionIndex] = cur;
                }
            }
        }
        CombatReplayActivePositions = activePositions.ToList();
        return CombatReplayActivePositions;
    }

    public IReadOnlyList<ParametricPoint3D> GetCombatReplayNonPolledRotations(ParsedEvtcLog log)
    {
        InitCombatReplay(log);
        return CombatReplay.Rotations;
    }

    public IReadOnlyList<ParametricPoint3D> GetCombatReplayPolledRotations(ParsedEvtcLog log)
    {
        InitCombatReplay(log);
        return CombatReplay.PolledRotations;
    }

    protected virtual IReadOnlyList<Segment> GetActiveSegmentsForCRTrim(ParsedEvtcLog log)
    {
        var (_, _, _, actives) = GetStatus(log);
        return actives;
    }
    private void TrimCombatReplay(ParsedEvtcLog log, CombatReplay replay)
    {
        var actives = GetActiveSegmentsForCRTrim(log);
        long trimStart = FirstAware;
        long trimEnd = LastAware;
        long previousActiveEnd = FirstAware;
        for (int i = 0; i < actives.Count - 1; i++)
        {
            if (i == 0)
            {
                trimStart = actives[i].Start;
            }
            else if (previousActiveEnd != actives[i].Start)
            {
                replay.HideInInterval(new Segment(previousActiveEnd, actives[i].Start));
            }
            previousActiveEnd = actives[i].End;
        }
        if (actives.Count > 0)
        {
            var last = actives[actives.Count - 1];
            if (actives.Count == 1)
            {
                trimStart = actives[0].Start;
            }
            else if (previousActiveEnd != last.Start)
            {
                replay.HideInInterval(new Segment(previousActiveEnd, last.Start));
            }
            trimEnd = last.End;
        }
        replay.HideInInterval(new(FirstAware, trimStart));
        replay.HideInInterval(new(trimEnd, LastAware));

        var visibilityEvents = log.CombatData.GetVisibilityEventsBySrc(AgentItem);
        var invisibleStart = FirstAware;
        for (var i = 0; i < visibilityEvents.Count; i++)
        {
            var visibilityEvent = visibilityEvents[i];
            if (!visibilityEvent.Visible)
            {
                invisibleStart = Math.Max(visibilityEvent.Time, FirstAware);
                // Agent spawned invisible
                if (i == 0)
                {
                    replay.HideInInterval(new(FirstAware, invisibleStart));
                }
                // Agent remained invisible
                if (i == visibilityEvents.Count - 1)
                {
                    replay.HideInInterval(new(invisibleStart, LastAware));
                }
            }
            else if (i > 0)
            {
                replay.HideInInterval(new(invisibleStart, Math.Min(visibilityEvent.Time, LastAware)));
            }
        }
        var gadgetAnimationEvents = log.CombatData.GetGadgetAnimationData(AgentItem);
        if (gadgetAnimationEvents.Count > 0)
        {
            // TODO find more hide related tokens
            var offToken = new Token("off");
            var offngoneToken = new Token("offngone");
            foreach (var gadgetAnimationEvent in gadgetAnimationEvents)
            {
                if (gadgetAnimationEvent.AnimationToken == offToken || gadgetAnimationEvent.AnimationToken == offngoneToken)
                {
                    replay.HideInInterval(new(gadgetAnimationEvent.Time, gadgetAnimationEvent.LoopEnd));
                }
            }
        }
        replay.Finalize(log);
    }

    [MemberNotNull(nameof(CombatReplay))]
    protected void InitCombatReplay(ParsedEvtcLog log)
    {
        if (CombatReplay != null)
        {
            return;
        }
        CombatReplay = AgentItem.PositionAttachedAgentItem != null ? new CombatReplayRotationOnly(log, this) : new CombatReplay(log, this);
        if (!log.CanCombatReplay)
        {
            // no combat replay support on log
            return;
        }
        if (AgentItem.IsEnglobedAgent)
        {
            // Use position data from englobing
            var parentActor = log.FindActor(AgentItem.EnglobingAgentItem);
            parentActor.InitCombatReplay(log);
            CombatReplay.CopyFrom(parentActor.CombatReplay);
        }
        else
        {
            if (AgentItem.PositionAttachedAgentItem != null)
            {
                var attachedActor = log.FindActor(AgentItem.PositionAttachedAgentItem);
                attachedActor.InitCombatReplay(log);
                CombatReplay.CopyPositionsFrom(attachedActor.CombatReplay);
            }
            foreach (MovementEvent movementEvent in log.CombatData.GetMovementData(AgentItem))
            {
                movementEvent.AddPoint3D(CombatReplay);
            }
            CombatReplay.PollingRate(log.LogData.LogDuration, AgentItem.Type == AgentItem.AgentType.Player);
        }
        TrimCombatReplay(log, CombatReplay);
    }

    protected CombatReplay GetCombatReplay(ParsedEvtcLog log)
    {
        InitCombatReplay(log);
        if (!CombatReplay.AdditionalDataHandled && !IsFakeActor && !AgentItem.IsEnglobingAgent)
        {
            CombatReplay.AdditionalDataHandled = true;
            InitAdditionalCombatReplayData(log, CombatReplay);
            // Additional data may impact CR lifespan
            CombatReplay.Finalize(log);
        }
        return CombatReplay;
    }

    internal IReadOnlyList<DecorationRenderingDescription> GetCombatReplayDecorationRenderableDescriptions(CombatReplayMap map, ParsedEvtcLog log, Dictionary<long, SkillItem> usedSkills, Dictionary<long, Buff> usedBuffs, StringToUlongHandler stringToUlongHandler)
    {
        return GetCombatReplay(log).Decorations.GetCombatReplayRenderableDescriptions(map, log, usedSkills, usedBuffs, stringToUlongHandler);
    }

    protected virtual void InitAdditionalCombatReplayData(ParsedEvtcLog log, CombatReplay replay)
    {
        foreach (var squadMarker in MarkerGUIDs.SquadOverheadMarkersHexGUIDs)
        {
            if (log.CombatData.TryGetMarkerEventsBySrcWithGUID(AgentItem, squadMarker, out var markerEvents))
            {
                foreach (MarkerEvent markerEvent in markerEvents)
                {
                    if (ParserIcons.SquadMarkerToIcon.TryGetValue(squadMarker, out var icon))
                    {
                        replay.Decorations.AddRotatedOverheadMarkerIcon(new Segment(markerEvent.Time, markerEvent.EndTime, 1), this, icon, 240f, 16, 1);
                    }
                }
            }
        }
    }

    public abstract SingleActorCombatReplayDescription GetCombatReplayDescription(CombatReplayMap map, ParsedEvtcLog log);

    private bool TryGetCurrentPoint(IReadOnlyList<ParametricPoint3D> points, long time, [NotNullWhen(true)] out Vector3? point, long forwardWindow = 0)
    {
        if (!InAwareTimes(time) || points.Count == 0)
        {
            point = default;
            return false;
        }
        if (forwardWindow != 0)
        {
            var parametric = points.FirstOrNull((in x) => x.Time >= time && x.Time <= time + forwardWindow)
                 ?? points.LastOrNull((in x) => x.Time <= time);
            if (parametric.HasValue)
            {
                point = parametric.Value.XYZ;
                return true;
            }

            point = default;
            return false;
        }

        int foundIndex = BinarySearchParametricPoints(points, time, 0, points.Count - 1);

        ParametricPoint3D position = points[foundIndex];

        point = position.XYZ;
        return true;
    }

    /// <param name="forwardWindow">Position will be looked up to time + forwardWindow if given</param>
    public bool TryGetCurrentPosition(ParsedEvtcLog log, long time, [NotNullWhen(true)] out Vector3? position, long forwardWindow = 0)
    {
        if (!HasCombatReplayPositions(log))
        {
            if (HasPositions(log))
            {
                return TryGetCurrentPoint(GetCombatReplayNonPolledPositions(log), time, out position, forwardWindow);
            }

            position = default;
            return false;
        }
        return TryGetCurrentPoint(GetCombatReplayPolledPositions(log), time, out position, forwardWindow);
    }

    public bool TryGetCurrentInterpolatedPosition(ParsedEvtcLog log, long time, [NotNullWhen(true)] out Vector3? position)
    {
        if (!HasCombatReplayPositions(log))
        {
            position = default;
            return false;
        }

        IReadOnlyList<ParametricPoint3D> positions = GetCombatReplayPolledPositions(log);
        var next = positions.FirstOrNull((in x) => x.Time >= time);
        var prev = positions.LastOrNull((in x) => x.Time <= time);
        if (prev.HasValue && next.HasValue)
        {
            long denom = next.Value.Time - prev.Value.Time;
            if (denom == 0)
            {
                position = prev.Value.XYZ;
            }
            else
            {
                float ratio = (float)(time - prev.Value.Time) / denom;
                position = Vector3.Lerp(prev.Value.XYZ, next.Value.XYZ, ratio);
            }
            return true;
        }
        else
        {
            var parametric = prev ?? next;
            if (parametric != null)
            {
                position = parametric.Value.XYZ;
                return true;
            }
            else
            {
                position = default;
                return false;
            }
        }
    }

    //TODO(Rennorb) @cleanup: There is an argument to be made here that in all the places where this is used you probably want to add a decoration either way, regardless if this fails or not.
    //Something to look into.
    /// <param name="forwardWindow">Rotation will be looked up to time + forwardWindow if given</param>
    public bool TryGetCurrentFacingDirection(ParsedEvtcLog log, long time, [NotNullWhen(true)] out Vector3? rotation, long forwardWindow = 0)
    {
        if (!HasCombatReplayRotations(log))
        {
            if (HasRotations(log))
            {
                return TryGetCurrentPoint(GetCombatReplayNonPolledRotations(log), time, out rotation, forwardWindow);
            }

            rotation = default;
            return false;
        }

        return TryGetCurrentPoint(GetCombatReplayPolledRotations(log), time, out rotation, forwardWindow);
    }

    #endregion COMBAT REPLAY

    #region CAST

    private CachingCollection<List<AnimatedCastEvent>>? _animatedCastEventsCache;
    public IReadOnlyList<AnimatedCastEvent> GetAnimatedCastEvents(ParsedEvtcLog log, long start, long end)
    {
        _animatedCastEventsCache ??= new CachingCollection<List<AnimatedCastEvent>>(log);
        if (!_animatedCastEventsCache.TryGetValue(start, end, out var list))
        {
            list = log.ParserSettings.ComputeCast ? log.CombatData.GetAnimatedCastData(AgentItem).Where(x => x.Time >= start && x.Time <= end).ToList() : [];
            _animatedCastEventsCache.Set(start, end, list);
        }
        return list;
    }

    public IReadOnlyList<AnimatedCastEvent> GetAnimatedCastEvents(ParsedEvtcLog log)
    {
        return GetAnimatedCastEvents(log, log.LogData.LogStart, log.LogData.LogEnd);
    }

    private CachingCollection<List<InstantCastEvent>>? _instantCastEventsCache;
    public IReadOnlyList<InstantCastEvent> GetInstantCastEvents(ParsedEvtcLog log, long start, long end)
    {
        _instantCastEventsCache ??= new CachingCollection<List<InstantCastEvent>>(log);
        if (!_instantCastEventsCache.TryGetValue(start, end, out var list))
        {
            list = log.ParserSettings.ComputeCast ? log.CombatData.GetInstantCastData(AgentItem).Where(x => x.Time >= start && x.Time <= end).ToList() : [];
            _instantCastEventsCache.Set(start, end, list);
        }
        return list;
    }

    public IReadOnlyList<InstantCastEvent> GetInstantCastEvents(ParsedEvtcLog log)
    {
        return GetInstantCastEvents(log, log.LogData.LogStart, log.LogData.LogEnd);
    }

    protected override void InitCastEvents(ParsedEvtcLog log)
    {
        var animationCastData = log.CombatData.GetAnimatedCastData(AgentItem);
        var instantCastData = log.CombatData.GetInstantCastData(AgentItem);
        CastEvents = new List<CastEvent>(animationCastData.Count + instantCastData.Count);
        if (log.ParserSettings.ComputeCast)
        {
            CastEvents.AddRange(animationCastData);
            CastEvents.AddRange(instantCastData);
            {
                var jumpEvents = log.CombatData.GetJumpEvents(AgentItem);
                CastEvents.AddRange(jumpEvents.Select(x => new CustomAnimatedCastEvent(AgentItem, log.SkillData.Get(Jumping), x.Time, x.LandingTime - x.Time, CastEvent.AnimationStatus.CustomMovement)).Where(x => x.ActualDuration > 0));
                /*var flyToEvents = log.CombatData.GetFlyToEvents(AgentItem);
                CastEvents.AddRange(flyToEvents.Select(x => new CustomAnimatedCastEvent(AgentItem, log.SkillData.Get(FlyTo), x.Time, x.LandingTime - x.Time)).Where(x => x.ActualDuration > 0));*/
                var gliderEvents = log.CombatData.GetGliderEvents(AgentItem);
                CastEvents.AddRange(gliderEvents.Select(x => new CustomAnimatedCastEvent(AgentItem, log.SkillData.Get(Gliding), x.Time, x.GliderClosedTime - x.Time, CastEvent.AnimationStatus.CustomMovement)).Where(x => x.ActualDuration > 0));
            }
            foreach (WeaponSwapEvent wepSwap in log.CombatData.GetWeaponSwapData(AgentItem))
            {
                if (CastEvents.Count > 0 && (wepSwap.Time - CastEvents.Last().Time) < ServerDelayConstant && CastEvents.Last().SkillID == WeaponSwap)
                {
                    CastEvents[^1] = wepSwap;
                }
                else
                {
                    CastEvents.Add(wepSwap);
                }
            }
            CastEvents.SortByTimeThenNegatedSwap();
            // Ignore on rotation render when the first and last casts of a minion are weapon swaps
            if (AgentItem.Master != null)
            {
                var firstCast = CastEvents.FirstOrDefault();
                if (firstCast is WeaponSwapEvent wseFirst)
                {
                    wseFirst.FlagAsSpecialSwap();
                }
                var lastCast = CastEvents.LastOrDefault();
                if (lastCast is WeaponSwapEvent wseLast)
                {
                    wseLast.FlagAsSpecialSwap();
                }
            }
        }
    }
    #endregion CAST

    #region STATISTICS

    private CachingCollectionWithTarget<DamageStatistics>? _dpsStats;
    public DamageStatistics GetDamageStats(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        InitDamageEvents(log);
        _dpsStats ??= new(DamageEventByDst.Count, log);

        if (!_dpsStats.TryGetValue(start, end, target, out var value))
        {
            value = new DamageStatistics(log, start, end, this, target);
            _dpsStats.Set(start, end, target, value);
        }
        return value;
    }

    public DamageStatistics GetDamageStats(ParsedEvtcLog log, long start, long end)
    {
        return GetDamageStats(null, log, start, end);
    }

    // Defense Stats

    private CachingCollectionWithTarget<DefensePerTargetStatistics>? _defenseStats;
    public DefensePerTargetStatistics GetDefenseStats(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        InitDamageTakenEvents(log);
        _defenseStats ??= new(DamageTakenEventsBySrc.Count, log);

        if (!_defenseStats.TryGetValue(start, end, target, out var value))
        {
            value = target != null ? new DefensePerTargetStatistics(log, start, end, this, target) : new DefenseAllStatistics(log, start, end, this);
            _defenseStats.Set(start, end, target, value);
        }
        return value;
    }

    public DefenseAllStatistics GetDefenseStats(ParsedEvtcLog log, long start, long end)
    {
        return (GetDefenseStats(null, log, start, end) as DefenseAllStatistics)!;
    }

    // Gameplay Stats

    private CachingCollection<GameplayStatistics>? _gameplayStats;
    public GameplayStatistics GetGameplayStats(ParsedEvtcLog log, long start, long end)
    {
        _gameplayStats ??= new(log);

        if (!_gameplayStats.TryGetValue(start, end, out var value))
        {
            value = new GameplayStatistics(log, start, end, this);
            _gameplayStats.Set(start, end, value);
        }
        return value;
    }

    private CachingCollectionWithTarget<OffensiveStatistics>? _offensiveStats;
    public OffensiveStatistics GetOffensiveStats(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        InitDamageEvents(log);
        _offensiveStats ??= new(DamageEventByDst.Count, log);

        if (!_offensiveStats.TryGetValue(start, end, target, out OffensiveStatistics? value))
        {
            value = new OffensiveStatistics(log, start, end, this, target);
            _offensiveStats.Set(start, end, target, value);
        }
        return value;
    }

    // Support stats
    public SupportAllStatistics GetSupportStats(ParsedEvtcLog log, long start, long end)
    {
        return (GetSupportStats(null, log, start, end) as SupportAllStatistics)!;
    }

    private CachingCollectionWithTarget<SupportPerAllyStatistics>? _supportStats;
    public SupportPerAllyStatistics GetSupportStats(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        _supportStats ??= new(10, log);

        if (!_supportStats.TryGetValue(start, end, target, out SupportPerAllyStatistics? value))
        {
            value = target != null ? new SupportPerAllyStatistics(log, start, end, this, target) : new SupportAllStatistics(log, start, end, this);
            _supportStats.Set(start, end, target, value);
        }
        return value;
    }

    private CachingCollection<SupportStatistics>? _toPlayerSupportStats;
    public SupportStatistics GetToAllySupportStats(ParsedEvtcLog log, long start, long end)
    {
        _toPlayerSupportStats ??= new(log);

        if (!_toPlayerSupportStats.TryGetValue(start, end, out var value))
        {
            value = new SupportStatistics(log, this, start, end);
            _toPlayerSupportStats.Set(start, end, value);
        }
        return value;
    }
    #endregion STATISTICS

    #region DAMAGE

    protected override void InitDamageEvents(ParsedEvtcLog log)
    {
        if (DamageEventByDst == null)
        {
            List<HealthDamageEvent> damageEvents;
            if (log.ParserSettings.ComputeDamage)
            {
                damageEvents = [.. log.CombatData.GetDamageData(AgentItem).Where(x => !x.ToFriendly)];
                var minionsList = GetMinions(log); //TODO_PERF(Rennorb @ average complexity
                foreach (Minions mins in minionsList)
                {
                    damageEvents.AddRange(mins.GetDamageEvents(null, log));
                }
                damageEvents.SortByTime();
            }
            else
            {
                damageEvents = [];
            }
            DamageEventByDst = damageEvents.GroupBy(x => x.To).ToDictionary(x => x.Key, x => x.ToList());
            DamageEventByDst[_nullAgent] = damageEvents;
        }
    }

    private CachingCollectionWithTarget<List<HealthDamageEvent>>? _justActorDamageCache;
    public IReadOnlyList<HealthDamageEvent> GetJustActorDamageEvents(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        InitDamageEvents(log);
        _justActorDamageCache ??= new(DamageEventByDst.Count, log);
        if (!_justActorDamageCache.TryGetValue(start, end, target, out var damageEvents))
        {
            damageEvents = GetDamageEvents(target, log, start, end).Where(x => x.From.Is(AgentItem)).ToList();
            _justActorDamageCache.Set(start, end, target, damageEvents);
        }
        return damageEvents;
    }
    public IEnumerable<HealthDamageEvent> GetJustActorDamageEvents(SingleActor? target, ParsedEvtcLog log)
    {
        return GetJustActorDamageEvents(target, log, log.LogData.LogStart, log.LogData.LogEnd);
    }

    protected override void InitDamageTakenEvents(ParsedEvtcLog log)
    {
        if (DamageTakenEventsBySrc == null)
        {
            List<HealthDamageEvent> damageTakenEvents = log.ParserSettings.ComputeDamage ? [.. log.CombatData.GetDamageTakenData(AgentItem)] : [];
            DamageTakenEventsBySrc = damageTakenEvents.GroupBy(x => x.From).ToDictionary(x => x.Key, x => x.ToList());
            DamageTakenEventsBySrc[_nullAgent] = damageTakenEvents;
        }
    }
    #region DAMAGE MOD ACCELERATORS
    private readonly Dictionary<DamageType, CachingCollectionWithTarget<List<HealthDamageEvent>>> _typedSelfHitDamageEvents = [];
    /// <summary>
    /// cached method for damage modifiers
    /// </summary>
    internal IReadOnlyList<HealthDamageEvent> GetJustActorHitDamageEvents(SingleActor? target, ParsedEvtcLog log, long start, long end, DamageType damageType)
    {
        InitDamageEvents(log);
        if (!_typedSelfHitDamageEvents.TryGetValue(damageType, out var damageEventsPerPhasePerTarget))
        {
            damageEventsPerPhasePerTarget = new(DamageEventByDst.Count, log);
            _typedSelfHitDamageEvents[damageType] = damageEventsPerPhasePerTarget;
        }
        if (!damageEventsPerPhasePerTarget.TryGetValue(start, end, target, out List<HealthDamageEvent>? dls))
        {
            dls = GetHitDamageEvents(target, log, start, end, damageType).Where(x => x.From.Is(AgentItem)).ToList();
            damageEventsPerPhasePerTarget.Set(start, end, target, dls);
        }
        return dls;
    }

    private readonly Dictionary<DamageType, CachingCollectionWithTarget<List<HealthDamageEvent>>> _typedMinionsHitDamageEvents = [];
    internal IReadOnlyList<HealthDamageEvent> GetJustMinionsHitDamageEvents(SingleActor? target, ParsedEvtcLog log, long start, long end, DamageType damageType)
    {
        InitDamageEvents(log);
        if (!_typedMinionsHitDamageEvents.TryGetValue(damageType, out var damageEventsPerPhasePerTarget))
        {
            damageEventsPerPhasePerTarget = new(DamageEventByDst.Count, log);
            _typedMinionsHitDamageEvents[damageType] = damageEventsPerPhasePerTarget;
        }
        if (!damageEventsPerPhasePerTarget.TryGetValue(start, end, target, out List<HealthDamageEvent>? dls))
        {
            dls = GetHitDamageEvents(target, log, start, end, damageType).Where(x => !x.From.Is(AgentItem)).ToList();
            damageEventsPerPhasePerTarget.Set(start, end, target, dls);
        }
        return dls;
    }

    private readonly Dictionary<DamageType, CachingCollectionWithTarget<List<HealthDamageEvent>>> _typedSelfHitAndAbsorbedDamageEvents = [];
    /// <summary>
    /// cached method for damage modifiers
    /// </summary>
    internal IReadOnlyList<HealthDamageEvent> GetJustActorHitAndAbsorbedDamageEvents(SingleActor? target, ParsedEvtcLog log, long start, long end, DamageType damageType)
    {
        InitDamageEvents(log);
        if (!_typedSelfHitAndAbsorbedDamageEvents.TryGetValue(damageType, out var damageEventsPerPhasePerTarget))
        {
            damageEventsPerPhasePerTarget = new(DamageEventByDst.Count, log);
            _typedSelfHitAndAbsorbedDamageEvents[damageType] = damageEventsPerPhasePerTarget;
        }
        if (!damageEventsPerPhasePerTarget.TryGetValue(start, end, target, out List<HealthDamageEvent>? dls))
        {
            dls = GetHitAndAbsorbedDamageEvents(target, log, start, end, damageType).Where(x => x.From.Is(AgentItem)).ToList();
            damageEventsPerPhasePerTarget.Set(start, end, target, dls);
        }
        return dls;
    }

    private readonly Dictionary<DamageType, CachingCollectionWithTarget<List<HealthDamageEvent>>> _typedMinionsHitAndAbsorbedDamageEvents = [];
    internal IReadOnlyList<HealthDamageEvent> GetJustMinionsHitAndAbsorbedDamageEvents(SingleActor? target, ParsedEvtcLog log, long start, long end, DamageType damageType)
    {
        InitDamageEvents(log);
        if (!_typedMinionsHitAndAbsorbedDamageEvents.TryGetValue(damageType, out var damageEventsPerPhasePerTarget))
        {
            damageEventsPerPhasePerTarget = new(DamageEventByDst.Count, log);
            _typedMinionsHitAndAbsorbedDamageEvents[damageType] = damageEventsPerPhasePerTarget;
        }
        if (!damageEventsPerPhasePerTarget.TryGetValue(start, end, target, out List<HealthDamageEvent>? dls))
        {
            dls = GetHitAndAbsorbedDamageEvents(target, log, start, end, damageType).Where(x => !x.From.Is(AgentItem)).ToList();
            damageEventsPerPhasePerTarget.Set(start, end, target, dls);
        }
        return dls;
    }
    #endregion DAMAGE MOD ACCELERATORS
    #endregion DAMAGE

    #region BREAKBAR DAMAGE
    private CachingCollectionWithTarget<List<BreakbarDamageEvent>>? _justActorBreakbarDamageCache;
    public IReadOnlyList<BreakbarDamageEvent> GetJustActorBreakbarDamageEvents(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        InitBreakbarDamageEvents(log);
        _justActorBreakbarDamageCache ??= new(BreakbarDamageEventsByDst.Count, log);
        if (!_justActorBreakbarDamageCache.TryGetValue(start, end, target, out var damageEvents))
        {
            damageEvents = GetBreakbarDamageEvents(target, log, start, end).Where(x => x.From.Is(AgentItem)).ToList();
            _justActorBreakbarDamageCache.Set(start, end, target, damageEvents);
        }
        return damageEvents;
    }

    protected override void InitBreakbarDamageEvents(ParsedEvtcLog log)
    {
        if (BreakbarDamageEventsByDst == null)
        {
            List<BreakbarDamageEvent> breakbarDamageEvents;
            if (log.ParserSettings.ComputeDamage)
            {
                breakbarDamageEvents = [.. log.CombatData.GetBreakbarDamageData(AgentItem).Where(x => !x.ToFriendly)];
                var minionsList = GetMinions(log); //TODO_PERF(Rennorb) @find average complexity
                foreach (Minions mins in minionsList)
                {
                    breakbarDamageEvents.AddRange(mins.GetBreakbarDamageEvents(null, log));
                }
                breakbarDamageEvents.SortByTime();
            }
            else
            {
                breakbarDamageEvents = [];
            }
            BreakbarDamageEventsByDst = breakbarDamageEvents.GroupBy(x => x.To).ToDictionary(x => x.Key, x => x.ToList());
            BreakbarDamageEventsByDst[_nullAgent] = breakbarDamageEvents;
        }
    }

    protected override void InitBreakbarDamageTakenEvents(ParsedEvtcLog log)
    {
        if (BreakbarDamageTakenEventsBySrc == null)
        {
            var breakbarDamageTakenEvents = log.ParserSettings.ComputeDamage ? new List<BreakbarDamageEvent>(log.CombatData.GetBreakbarDamageTakenData(AgentItem)) : [];
            BreakbarDamageTakenEventsBySrc = breakbarDamageTakenEvents.GroupBy(x => x.From).ToDictionary(x => x.Key, x => x.ToList());
            BreakbarDamageTakenEventsBySrc[_nullAgent] = breakbarDamageTakenEvents;
        }
    }

    #endregion BREAKBAR DAMAGE

    #region CROWD CONTROL
    private CachingCollectionWithTarget<List<CrowdControlEvent>>? _justActorCrowdControlCache;
    public IReadOnlyList<CrowdControlEvent> GetJustOutgoingActorCrowdControlEvents(SingleActor? target, ParsedEvtcLog log, long start, long end)
    {
        InitOutgoingCrowdControlEvents(log);
        _justActorCrowdControlCache ??= new(OutgoingCrowdControlEventsByDst.Count, log);
        if (!_justActorCrowdControlCache.TryGetValue(start, end, target, out var ccEvents))
        {
            ccEvents = GetOutgoingCrowdControlEvents(target, log, start, end).Where(x => x.From.Is(AgentItem)).ToList();
            _justActorCrowdControlCache.Set(start, end, target, ccEvents);
        }
        return ccEvents;
    }

    protected override void InitOutgoingCrowdControlEvents(ParsedEvtcLog log)
    {
        if (OutgoingCrowdControlEventsByDst == null)
        {
            List<CrowdControlEvent> outgoingCrowdControlEvents;
            if (log.ParserSettings.ComputeDamage)
            {
                outgoingCrowdControlEvents = [.. log.CombatData.GetOutgoingCrowdControlData(AgentItem).Where(x => !x.ToFriendly)];
                var minionsList = GetMinions(log); //TODO_PERF(Rennorb) @find average complexity
                foreach (Minions mins in minionsList)
                {
                    outgoingCrowdControlEvents.AddRange(mins.GetOutgoingCrowdControlEvents(null, log));
                }
                outgoingCrowdControlEvents.SortByTime();
            }
            else
            {
                outgoingCrowdControlEvents = [];
            }
            OutgoingCrowdControlEventsByDst = outgoingCrowdControlEvents.GroupBy(x => x.To).ToDictionary(x => x.Key, x => x.ToList());
            OutgoingCrowdControlEventsByDst[_nullAgent] = outgoingCrowdControlEvents;
        }
    }

    protected override void InitIncomingCrowdControlEvents(ParsedEvtcLog log)
    {
        if (IncomingCrowdControlEventsBySrc == null)
        {
            var incomingCrowdControlEvents = log.ParserSettings.ComputeDamage ? new List<CrowdControlEvent>(log.CombatData.GetIncomingCrowdControlData(AgentItem)) : [];
            IncomingCrowdControlEventsBySrc = incomingCrowdControlEvents.GroupBy(x => x.From).ToDictionary(x => x.Key, x => x.ToList());
            IncomingCrowdControlEventsBySrc[_nullAgent] = incomingCrowdControlEvents;
        }
    }

    #endregion CROWD CONTROL


    public virtual IReadOnlyList<AchievementEligibilityEvent> GetAchievementEligibilityEvents(ParsedEvtcLog log)
    {
        return [];
    }


    // https://www.c-sharpcorner.com/blogs/binary-search-implementation-using-c-sharp1
    private static int BinarySearchParametricPoints(IReadOnlyList<ParametricPoint3D> position, long time, int minIndex, int maxIndex)
    {
        if (position.Count == 0)
        {
            return -1;
        }

        if (position[minIndex].Time > time)
        {
            return minIndex;
        }

        if (position[maxIndex].Time < time)
        {
            return maxIndex;
        }

        if (minIndex > maxIndex)
        {
            return minIndex;
        }
        else
        {
            int midIndex = (minIndex + maxIndex) / 2;
            if (time == position[midIndex].Time)
            {
                return midIndex;
            }
            else if (time < position[midIndex].Time)
            {
                return BinarySearchParametricPoints(position, time, minIndex, midIndex - 1);
            }
            else
            {
                return BinarySearchParametricPoints(position, time, midIndex + 1, maxIndex);
            }
        }
    }
}

public static partial class ListExt
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void SortByFirstAware<T>(this List<T> list) where T : SingleActor
    {
        list.AsSpan().SortStable((a, b) => a.FirstAware.CompareTo(b.FirstAware));
    }
}
