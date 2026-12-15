using GW2EIEvtcParser.ParsedData;
using static GW2EIEvtcParser.ParserHelper;

namespace GW2EIEvtcParser.EIData;

partial class SingleActor
{
    #region STATES
    private IReadOnlyList<Segment>? _healthUpdates;
    private IReadOnlyList<Segment>? _breakbarPercentUpdates;
    private IReadOnlyList<Segment>? _barrierUpdates;



    public IReadOnlyList<Segment> GetHealthUpdates(ParsedEvtcLog log)
    {
        if (_healthUpdates == null)
        {
            var events = new List<(long Time, HealthUpdateEvent evt)>(log.CombatData.GetHealthUpdateEvents(AgentItem).Count + 1);
            if (AgentItem.IsEnglobedAgent)
            {
                var firstEvent = log.CombatData.GetHealthUpdateEvents(EnglobingAgentItem).LastOrDefault(x => x.Time < FirstAware);
                if (firstEvent != null)
                {
                    events.Add((FirstAware, firstEvent));
                }
            }
            events.AddRange(log.CombatData.GetHealthUpdateEvents(AgentItem).Select(x => (x.Time, x)));
            _healthUpdates = ListFromStates(events.Select(x => x.evt.ToState(x.Time)), events.Count, log.LogData.LogStart, log.LogData.LogEnd);
        }

        return _healthUpdates;
    }

    public IReadOnlyList<Segment> GetBreakbarPercentUpdates(ParsedEvtcLog log)
    {
        if (_breakbarPercentUpdates == null)
        {
            var events = new List<(long Time, BreakbarPercentEvent evt)>(log.CombatData.GetBreakbarPercentEvents(AgentItem).Count + 1);
            if (AgentItem.IsEnglobedAgent)
            {
                var firstEvent = log.CombatData.GetBreakbarPercentEvents(EnglobingAgentItem).LastOrDefault(x => x.Time < FirstAware);
                if (firstEvent != null)
                {
                    events.Add((FirstAware, firstEvent));
                }
            }
            events.AddRange(log.CombatData.GetBreakbarPercentEvents(AgentItem).Select(x => (x.Time, x)));
            _breakbarPercentUpdates = ListFromStates(events.Select(x => x.evt.ToState(x.Time)), events.Count, log.LogData.LogStart, log.LogData.LogEnd);
        }

        return _breakbarPercentUpdates;
    }

    public IReadOnlyList<Segment> GetBarrierUpdates(ParsedEvtcLog log)
    {
        if (_barrierUpdates == null)
        {
            var events = new List<(long Time, BarrierUpdateEvent evt)>(log.CombatData.GetBarrierUpdateEvents(AgentItem).Count + 1);
            if (AgentItem.IsEnglobedAgent)
            {
                var firstEvent = log.CombatData.GetBarrierUpdateEvents(EnglobingAgentItem).LastOrDefault(x => x.Time < FirstAware);
                if (firstEvent != null)
                {
                    events.Add((FirstAware, firstEvent));
                }
            }
            events.AddRange(log.CombatData.GetBarrierUpdateEvents(AgentItem).Select(x => (x.Time, x)));
            _barrierUpdates = ListFromStates(events.Select(x => x.evt.ToState(x.Time)), events.Count, log.LogData.LogStart, log.LogData.LogEnd);
        }

        return _barrierUpdates;
    }

    //TODO(Rennorb) @cleanup
    private static IReadOnlyList<Segment> ListFromStates(IEnumerable<(long Start, double State)> states, int stateCount, long logStart, long logEnd)
    {
        if (stateCount == 0)
        {
            return [];
        }

        //TODO_PERF(Rennorb)
        var res = new List<Segment>(stateCount);
        double lastValue = states.First().State;
        foreach ((long start, double state) in states)
        {
            long end = Math.Min(Math.Max(start, logStart), logEnd);
            if (res.Count == 0)
            {
                res.Add(new Segment(logStart, end, lastValue));
            }
            else
            {
                res.Add(new Segment(res.Last().End, end, lastValue));
            }
            lastValue = state;
        }
        res.Add(new Segment(res.Last().End, logEnd, lastValue));

        //TODO_PERF(Rennorb)
        res.RemoveAll(x => x.Start >= x.End);
        res.FuseConsecutive();

        return res;
    }

    private static double GetPercentValue(IReadOnlyList<Segment> segments, long time)
    {
        int foundIndex = segments.BinarySearchSegments(time, 0, segments.Count - 1);
        if (foundIndex >= 0)
        {
            Segment found = segments[foundIndex];
            if (found.ContainsPoint(time))
            {
                return found.Value;
            }
        }

        return -1.0;
    }

    public double GetCurrentHealthPercent(ParsedEvtcLog log, long time)
    {
        IReadOnlyList<Segment> hps = GetHealthUpdates(log);
        if (hps.Count == 0)
        {
            return -1.0;
        }

        return GetPercentValue(hps, time);
    }

    public double GetCurrentBarrierPercent(ParsedEvtcLog log, long time)
    {
        IReadOnlyList<Segment> barriers = GetBarrierUpdates(log);
        if (barriers.Count == 0)
        {
            return -1.0;
        }

        return GetPercentValue(barriers, time);
    }
    #endregion STATES
    #region DAMAGE
    private readonly Dictionary<DamageType, CachingCollectionWithTarget<InterpolatedGraph<int>>> _damageList1S = [];
    private readonly Dictionary<DamageType, CachingCollectionWithTarget<InterpolatedGraph<int>>> _damageTakenList1S = [];

    private readonly Dictionary<DamageType, CachingCollectionWithTarget<InterpolatedGraph<int>>> _damageListDelta1S = [];
    private readonly Dictionary<DamageType, CachingCollectionWithTarget<InterpolatedGraph<int>>> _damageTakenListDelta1S = [];
    private static InterpolatedGraph<int> ComputeDamageGraph(IEnumerable<HealthDamageEvent> dls, long start, long end)
    {
        var graph = new InterpolatedGraph<int>(start, end, 1000);
        var graphValues = graph._values;
        // fill the graph
        int previousTime = 0;
        foreach (HealthDamageEvent dl in dls)
        {
            int time = (int)Math.Ceiling((dl.Time - start) / 1000.0);
            if (time != previousTime)
            {
                for (int i = previousTime + 1; i <= time; i++)
                {
                    graphValues[i] = graphValues[previousTime];
                }
            }
            previousTime = time;
            graphValues[time] += dl.HealthDamage;
        }

        for (int i = previousTime + 1; i < graphValues.Length; i++)
        {
            graphValues[i] = graphValues[previousTime];
        }

        return graph;
    }

    public InterpolatedGraph<int> GetDamageGraph(ParsedEvtcLog log, long start, long end, SingleActor? target, DamageType damageType = DamageType.All)
    {
        InitDamageEvents(log);
        if (!_damageList1S.TryGetValue(damageType, out var graphs))
        {
            graphs = new(DamageEventByDst.Count, log);
            _damageList1S[damageType] = graphs;
        }

        if (!graphs.TryGetValue(start, end, target, out var graph))
        {
            graph = ComputeDamageGraph(GetHitDamageEvents(target, log, start, end, damageType), start, end);
            //
            graphs.Set(start, end, target, graph);
        }

        return graph;
    }

    public InterpolatedGraph<int> GetDamageGraphDelta(ParsedEvtcLog log, long start, long end, SingleActor? target, DamageType damageType = DamageType.All)
    {
        InitDamageEvents(log);
        if (!_damageListDelta1S.TryGetValue(damageType, out var graphs))
        {
            graphs = new(DamageEventByDst.Count, log);
            _damageListDelta1S[damageType] = graphs;
        }

        if (!graphs.TryGetValue(start, end, target, out var graph))
        {
            var graph1S = GetDamageGraph(log, start, end, target, damageType);
            graph = new InterpolatedGraph<int>(start, end, 1000);
            var graphValue = graph._values;
            for (int i = graph1S.Values.Count - 1; i > 0; i--)
            {
                graphValue[i] = graph1S.Values[i] - graph1S.Values[i - 1];
            }
            //
            graphs.Set(start, end, target, graph);
        }
        return graph;
    }

    public InterpolatedGraph<int> GetDamageTakenGraph(ParsedEvtcLog log, long start, long end, SingleActor? target, DamageType damageType = DamageType.All)
    {
        InitDamageTakenEvents(log);
        if (!_damageTakenList1S.TryGetValue(damageType, out var graphs))
        {
            graphs = new(DamageTakenEventsBySrc.Count, log);
            _damageTakenList1S[damageType] = graphs;
        }

        if (!graphs.TryGetValue(start, end, target, out var graph))
        {
            graph = ComputeDamageGraph(GetHitDamageTakenEvents(target, log, start, end, damageType), start, end);
            //
            graphs.Set(start, end, target, graph); ;
        }

        return graph;
    }

    public InterpolatedGraph<int> GetDamageTakenGraphDelta(ParsedEvtcLog log, long start, long end, SingleActor? target, DamageType damageType = DamageType.All)
    {
        InitDamageTakenEvents(log);
        if (!_damageTakenListDelta1S.TryGetValue(damageType, out var graphs))
        {
            graphs = new(DamageTakenEventsBySrc.Count, log);
            _damageTakenListDelta1S[damageType] = graphs;
        }

        if (!graphs.TryGetValue(start, end, target, out var graph))
        {
            var graph1S = GetDamageTakenGraph(log, start, end, target, damageType);
            graph = new InterpolatedGraph<int>(start, end, 1000);
            var graphValue = graph._values;
            for (int i = graph1S.Values.Count - 1; i > 0; i--)
            {
                graphValue[i] = graph1S.Values[i] - graph1S.Values[i - 1];
            }
            //
            graphs.Set(start, end, target, graph);
        }
        return graph;
    }
    #endregion DAMAGE
    #region BREAKBAR DAMAGE

    private CachingCollectionWithTarget<InterpolatedGraph<double>>? _breakbarDamageList1S;
    private CachingCollectionWithTarget<InterpolatedGraph<double>>? _breakbarDamageTakenList1S;

    private CachingCollectionWithTarget<InterpolatedGraph<double>>? _breakbarDamageListDelta1S;
    private CachingCollectionWithTarget<InterpolatedGraph<double>>? _breakbarDamageTakenListDelta1S;
    private static InterpolatedGraph<double> ComputeBreakbarDamageGraph(IEnumerable<BreakbarDamageEvent> dls, long start, long end)
    {
        var graph = new InterpolatedGraph<double>(start, end, 1000);
        var graphValue = graph._values;
        // fill the graph
        int previousTime = 0;
        foreach (BreakbarDamageEvent dl in dls)
        {
            int time = (int)Math.Ceiling((dl.Time - start) / 1000.0);
            if (time != previousTime)
            {
                for (int i = previousTime + 1; i <= time; i++)
                {
                    graphValue[i] = graphValue[previousTime];
                }
            }
            previousTime = time;
            graphValue[time] += dl.BreakbarDamage;
        }

        for (int i = previousTime + 1; i < graphValue.Length; i++)
        {
            graphValue[i] = graphValue[previousTime];
        }

        return graph;
    }

    public InterpolatedGraph<double>? GetBreakbarDamageGraph(ParsedEvtcLog log, long start, long end, SingleActor? target)
    {
        if (!log.CombatData.HasBreakbarDamageData)
        {
            return null;
        }
        InitBreakbarDamageEvents(log);
        _breakbarDamageList1S ??= new(BreakbarDamageEventsByDst.Count, log);

        if (_breakbarDamageList1S.TryGetValue(start, end, target, out var res))
        {
            return res;
        }

        var brkDmgList = ComputeBreakbarDamageGraph(GetBreakbarDamageEvents(target, log, start, end), start, end);
        _breakbarDamageList1S.Set(start, end, target, brkDmgList);
        return brkDmgList;
    }

    public InterpolatedGraph<double>? GetBreakbarDamageGraphDelta(ParsedEvtcLog log, long start, long end, SingleActor? target)
    {
        if (!log.CombatData.HasBreakbarDamageData)
        {
            return null;
        }
        InitBreakbarDamageEvents(log);
        _breakbarDamageListDelta1S ??= new(BreakbarDamageEventsByDst.Count, log);
        if (_breakbarDamageListDelta1S.TryGetValue(start, end, target, out var res))
        {
            return res;
        }

        var brkDmgList1S = GetBreakbarDamageGraph(log, start, end, target);
        if (brkDmgList1S == null)
        {
            return null;
        }
        var brkDmgList = new InterpolatedGraph<double>(start, end, 1000);
        for (int i = brkDmgList1S.Values.Count - 1; i > 0; i--)
        {
            brkDmgList._values[i] = brkDmgList1S.Values[i] - brkDmgList1S.Values[i - 1];
        }
        _breakbarDamageListDelta1S.Set(start, end, target, brkDmgList);
        return brkDmgList;
    }

    public InterpolatedGraph<double>? GetBreakbarDamageTakenGraph(ParsedEvtcLog log, long start, long end, SingleActor? target)
    {
        if (!log.CombatData.HasBreakbarDamageData)
        {
            return null;
        }
        InitBreakbarDamageTakenEvents(log);
        _breakbarDamageTakenList1S ??= new(BreakbarDamageTakenEventsBySrc.Count, log);

        if (_breakbarDamageTakenList1S.TryGetValue(start, end, target, out var res))
        {
            return res;
        }

        var brkDmgList = ComputeBreakbarDamageGraph(GetBreakbarDamageTakenEvents(target, log, start, end), start, end);
        _breakbarDamageTakenList1S.Set(start, end, target, brkDmgList);
        return brkDmgList;
    }

    public InterpolatedGraph<double>? GetBreakbarDamageTakenGraphDelta(ParsedEvtcLog log, long start, long end, SingleActor? target)
    {
        if (!log.CombatData.HasBreakbarDamageData)
        {
            return null;
        }
        InitBreakbarDamageTakenEvents(log);
        _breakbarDamageTakenListDelta1S ??= new(BreakbarDamageTakenEventsBySrc.Count, log);
        if (_breakbarDamageTakenListDelta1S.TryGetValue(start, end, target, out var res))
        {
            return res;
        }

        var brkDmgList1S = GetBreakbarDamageTakenGraph(log, start, end, target);
        if (brkDmgList1S == null)
        {
            return null;
        }
        var brkDmgList = new InterpolatedGraph<double>(start, end, 1000);
        for (int i = brkDmgList1S.Values.Count - 1; i > 0; i--)
        {
            brkDmgList._values[i] = brkDmgList1S.Values[i] - brkDmgList1S.Values[i - 1];
        }
        _breakbarDamageTakenListDelta1S.Set(start, end, target, brkDmgList);
        return brkDmgList;
    }
    #endregion BREAKBAR DAMAGE

}
