using GW2EIGW2API;
using Tracing;
using static GW2EIEvtcParser.ArcDPSEnums;
using static GW2EIEvtcParser.ParserHelper;

namespace GW2EIEvtcParser.ParsedData;

partial class CombatData
{

    internal void AddStateChangeEvent(long logStart, CombatItem stateChangeEvent, AgentData agentData,
        SkillData skillData, List<WeaponSwapEvent> wepSwaps,
        List<BuffEvent> buffEvents, List<StunBreakEvent> stunBreakEvents, EvtcParserSettings settings,
        GW2APIController apiController)
    {
        var statusEvents = _statusEvents;
        var metaDataEvents = _metaDataEvents;
        switch (stateChangeEvent.IsStateChange)
        {
            case StateChange.EnterCombat:
                var enterCombatEvt = new EnterCombatEvent(stateChangeEvent, agentData);
                Add(statusEvents.EnterCombatEvents, enterCombatEvt.Src, enterCombatEvt);
                break;
            case StateChange.ExitCombat:
                var exitCombatEvt = new ExitCombatEvent(stateChangeEvent, agentData);
                Add(statusEvents.ExitCombatEvents, exitCombatEvt.Src, exitCombatEvt);
                break;
            case StateChange.ChangeUp:
                var aliveEvt = new AliveEvent(stateChangeEvent, agentData);
                Add(statusEvents.AliveEvents, aliveEvt.Src, aliveEvt);
                break;
            case StateChange.ChangeDead:
                var deadEvt = new DeadEvent(stateChangeEvent, agentData);
                Add(statusEvents.DeadEvents, deadEvt.Src, deadEvt);
                break;
            case StateChange.ChangeDown:
                var downEvt = new DownEvent(stateChangeEvent, agentData);
                Add(statusEvents.DownEvents, downEvt.Src, downEvt);
                break;
            case StateChange.Spawn:
                var spawnEvt = new SpawnEvent(stateChangeEvent, agentData);
                Add(statusEvents.SpawnEvents, spawnEvt.Src, spawnEvt);
                break;
            case StateChange.Despawn:
                var despawnEvt = new DespawnEvent(stateChangeEvent, agentData);
                Add(statusEvents.DespawnEvents, despawnEvt.Src, despawnEvt);
                break;
            case StateChange.HealthUpdate:
                var healthEvt = new HealthUpdateEvent(stateChangeEvent, agentData);
                Add(statusEvents.HealthUpdateEvents, healthEvt.Src, healthEvt);
                break;
            case StateChange.BarrierUpdate:
                var barrierEvt = new BarrierUpdateEvent(stateChangeEvent, agentData);
                Add(statusEvents.BarrierUpdateEvents, barrierEvt.Src, barrierEvt);
                break;
            case StateChange.InstanceStart:
                metaDataEvents.InstanceStartEvent = new InstanceStartEvent(stateChangeEvent, logStart);
                break;
            case StateChange.SquadCombatStart:
                if (stateChangeEvent.Value == 0 || stateChangeEvent.BuffDmg == 0)
                {
                    break;
                }
                var squadCombatStart = new SquadCombatStartEvent(stateChangeEvent);
                metaDataEvents.SquadCombatStartEvents.Add(squadCombatStart);
                if (metaDataEvents.LogStartEvent != null || (metaDataEvents.LogEndEvent != null && metaDataEvents.LogEndEvent.ServerUnixTimeStamp <= squadCombatStart.ServerUnixTimeStamp))
                {
                    break;
                }
                metaDataEvents.LogStartEvent = new SquadCombatStartEvent(stateChangeEvent);
                break;
            case StateChange.LogNPCUpdate:
                metaDataEvents.LogNPCUpdateEvents.Add(new LogNPCUpdateEvent(stateChangeEvent, agentData));
                break;
            case StateChange.SquadCombatEnd:
                if (stateChangeEvent.Value == 0 || stateChangeEvent.BuffDmg == 0)
                {
                    break;
                }
                var squadCombatEndEvent = new SquadCombatEndEvent(stateChangeEvent);
                metaDataEvents.LogEndEvent = squadCombatEndEvent;
                metaDataEvents.SquadCombatEndEvents.Add(squadCombatEndEvent);
                break;
            case StateChange.MaxHealthUpdate:
                var maxHealthEvt = new MaxHealthUpdateEvent(stateChangeEvent, agentData);
                Add(statusEvents.MaxHealthUpdateEvents, maxHealthEvt.Src, maxHealthEvt);
                Add(statusEvents.MaxHealthUpdateEventsByMaxHP, maxHealthEvt.MaxHealth, maxHealthEvt);
                break;
            case StateChange.PointOfView:
                if (settings.AnonymousPlayers || stateChangeEvent.SrcAgent == 0)
                {
                    break;
                }
                metaDataEvents.PointOfViewEvent = new PointOfViewEvent(stateChangeEvent, agentData);
                break;
            case StateChange.Language:
                metaDataEvents.LanguageEvent = new LanguageEvent(stateChangeEvent);
                break;
            case StateChange.GWBuild:
                if (stateChangeEvent.SrcAgent == 0)
                {
                    break;
                }
                metaDataEvents.GW2BuildEvent = new GW2BuildEvent(stateChangeEvent);
                break;
            case StateChange.ShardID:
                metaDataEvents.ShardEvent = new ShardEvent(stateChangeEvent, metaDataEvents.MapIDEvent, apiController);
                break;
            case StateChange.Reward:
#if !NO_REWARDS
                _rewardEvents.Add(new RewardEvent(stateChangeEvent));
#endif
                break;
            case StateChange.TeamChange:
                var tcEvt = new TeamChangeEvent(stateChangeEvent, agentData);
                Add(statusEvents.TeamChangeEvents, tcEvt.Src, tcEvt);
                break;
            case StateChange.AttackTarget:
                var aTEvt = new AttackTargetEvent(stateChangeEvent, agentData);
                metaDataEvents.AttackTargetEvents.Add(aTEvt);
                Add(metaDataEvents.AttackTargetEventsBySrc, aTEvt.Src, aTEvt);
                metaDataEvents.AttackTargetEventByAttackTarget[aTEvt.AttackTarget] = aTEvt;
                break;
            case StateChange.Targetable:
                if (stateChangeEvent.DstAgent < 2) // 2 means unsupported, we ignore those
                {
                    var tarEvt = new TargetableEvent(stateChangeEvent, agentData);
                    if (statusEvents.TargetableEventsBySrc.TryGetValue(tarEvt.Src, out var targetableEvents))
                    {
                        var lastTargetable = targetableEvents[^1];
                        if (lastTargetable.Targetable != tarEvt.Targetable)
                        {
                            targetableEvents.Add(tarEvt);
                        }
                    }
                    else
                    {
                        Add(statusEvents.TargetableEventsBySrc, tarEvt.Src, tarEvt);
                    }
                }
                if (stateChangeEvent.Build >= ArcDPSBuilds.VisibilityInTargetableStateChange && stateChangeEvent.Build < ArcDPSBuilds.VisibilityOnStateChange && stateChangeEvent.Value < 2) // 2 means unsupported, we ignore those
                {
                    var visEvt = new VisibilityEvent(stateChangeEvent, agentData);
                    if (statusEvents.VisibilityEventsBySrc.TryGetValue(visEvt.Src, out var visibilityEvents))
                    {
                        var lastVisibility = visibilityEvents[^1];
                        if (lastVisibility.Visible != visEvt.Visible)
                        {
                            visibilityEvents.Add(visEvt);
                        }
                    }
                    else
                    {
                        Add(statusEvents.VisibilityEventsBySrc, visEvt.Src, visEvt);
                    }
                }
                break;
            case StateChange.MapID:
                metaDataEvents.MapIDEvent = new MapIDEvent(stateChangeEvent);
                break;
            case StateChange.MapChange:
                metaDataEvents.MapChangeEvents.Add(new MapChangeEvent(stateChangeEvent));
                break;
            case StateChange.Guild:
                if (settings.AnonymousPlayers)
                {
                    break;
                }
                var gEvt = new GuildEvent(stateChangeEvent, agentData);
                Add(metaDataEvents.GuildEvents, gEvt.Src, gEvt);
                break;
            case StateChange.BuffInfo:
            case StateChange.BuffFormula:
                if (metaDataEvents.BuffInfoEventByBuffID.TryGetValue(stateChangeEvent.SkillID, out var buffInfoEvent))
                {
                    buffInfoEvent.CompleteBuffInfoEvent(stateChangeEvent);
                }
                else
                {
                    buffInfoEvent = new BuffInfoEvent(stateChangeEvent, skillData);
                    metaDataEvents.BuffInfoEventByBuffID[stateChangeEvent.SkillID] = buffInfoEvent;
                }
                if (stateChangeEvent.IsStateChange == StateChange.BuffInfo)
                {
                    if (metaDataEvents.BuffInfoEventsByCategory.TryGetValue(buffInfoEvent.CategoryByte, out var bdEvtList))
                    {
                        bdEvtList.Add(buffInfoEvent);
                    }
                    else
                    {
                        metaDataEvents.BuffInfoEventsByCategory[buffInfoEvent.CategoryByte] = [buffInfoEvent];
                    }
                }
                break;
            case StateChange.SkillInfo:
            case StateChange.SkillTiming:
            case StateChange.SkillStep:
                if (metaDataEvents.SkillInfoEventBySkillID.TryGetValue(stateChangeEvent.SkillID, out var skillInfoEvent))
                {
                    skillInfoEvent.CompleteSkillInfoEvent(stateChangeEvent);
                }
                else
                {
                    skillInfoEvent = new SkillInfoEvent(stateChangeEvent, skillData);
                    metaDataEvents.SkillInfoEventBySkillID[stateChangeEvent.SkillID] = skillInfoEvent;
                    metaDataEvents.SkillInfoEvents.Add(skillInfoEvent);
                }
                break;
            case StateChange.BreakbarState:
                var bSEvt = new BreakbarStateEvent(stateChangeEvent, agentData);
                Add(statusEvents.BreakbarStateEvents, bSEvt.Src, bSEvt);
                break;
            case StateChange.BreakbarPercent:
                var bPEvt = new BreakbarPercentEvent(stateChangeEvent, agentData);
                if (double.IsFinite(bPEvt.BreakbarPercent))
                {
                    Add(statusEvents.BreakbarPercentEvents, bPEvt.Src, bPEvt);
                }
                break;
            case StateChange.Integrity:
                metaDataEvents.ErrorEvents.Add(new ErrorEvent(stateChangeEvent));
                break;
            case StateChange.Marker:
                var markerEvent = new MarkerEvent(stateChangeEvent, agentData, metaDataEvents.MarkerGUIDEventsByMarkerID);
                if (stateChangeEvent.Build >= ArcDPSBuilds.NewMarkerEventBehavior)
                {
                    // End event
                    if (markerEvent.IsEnd)
                    {
                        // An end event ends all previous markers
                        if (statusEvents.MarkerEventsBySrc.TryGetValue(markerEvent.Src, out var markers))
                        {
                            for (int i = markers.Count - 1; i >= 0; i--)
                            {
                                MarkerEvent preMarker = markers[i];
                                if (!preMarker.EndNotSet)
                                {
                                    break;
                                }
                                preMarker.SetEndTime(markerEvent.Time);
                            }
                        }
                        break;
                    }
                    else if (statusEvents.MarkerEventsBySrc.TryGetValue(markerEvent.Src, out var markers))
                    {
                        for (int i = markers.Count - 1; i >= 0; i--)
                        {
                            MarkerEvent preMarker = markers[i];
                            // We can't have the same markers active at the same time on one Src
                            if (preMarker.MarkerID == markerEvent.MarkerID)
                            {
                                if (preMarker.Time <= markerEvent.Time && preMarker.EndTime > markerEvent.Time)
                                {
                                    preMarker.SetEndTime(markerEvent.Time);
                                }
                                break;
                            }
                        }
                    }
                }
                else
                {
                    // End event
                    if (markerEvent.IsEnd)
                    {
                        // Find last marker on agent and set an end time on it
                        if (statusEvents.MarkerEventsBySrc.TryGetValue(markerEvent.Src, out var markers))
                        {
                            markers.LastOrDefault()?.SetEndTime(markerEvent.Time);
                        }
                        break;
                    }
                    else if (statusEvents.MarkerEventsBySrc.TryGetValue(markerEvent.Src, out var markers))
                    {
                        MarkerEvent? lastMarker = markers.LastOrDefault();
                        if (lastMarker != null)
                        {
                            // Ignore current if last marker on agent is the same and end not set
                            if (lastMarker.MarkerID == markerEvent.MarkerID && lastMarker.EndNotSet)
                            {
                                break;
                            }
                            // Otherwise update end time and put current in the event pool
                            lastMarker.SetEndTime(markerEvent.Time);
                        }
                    }
                }
                statusEvents.MarkerEvents.Add(markerEvent);
                Add(statusEvents.MarkerEventsBySrc, markerEvent.Src, markerEvent);
                Add(statusEvents.MarkerEventsByID, markerEvent.MarkerID, markerEvent);
                break;
            case StateChange.Velocity:
                var velEvt = new VelocityEvent(stateChangeEvent, agentData);
                Add(statusEvents.MovementEvents, velEvt.Src, velEvt);
                break;
            case StateChange.Rotation:
                var rotEvt = new RotationEvent(stateChangeEvent, agentData);
                Add(statusEvents.MovementEvents, rotEvt.Src, rotEvt);
                break;
            case StateChange.Position:
                var posEvt = new PositionEvent(stateChangeEvent, agentData);
                Add(statusEvents.MovementEvents, posEvt.Src, posEvt);
                break;
            case StateChange.Teleport:
                var tpEvt = new TeleportEvent(stateChangeEvent, agentData);
                Add(statusEvents.MovementEvents, tpEvt.Src, tpEvt);
                break;
            case StateChange.WeaponSwap:
                wepSwaps.Add(new WeaponSwapEvent(stateChangeEvent, agentData, skillData));
                break;
            case StateChange.StackActive:
                buffEvents.Add(new BuffStackActiveEvent(stateChangeEvent, agentData, skillData));
                break;
            case StateChange.StackDeactive:
                buffEvents.Add(new BuffStackDeactiveEvent(stateChangeEvent, agentData, skillData));
                break;
            case StateChange.TickRate:
                metaDataEvents.TickRateEvents.Add(new TickRateEvent(stateChangeEvent));
                break;
            case StateChange.Last90BeforeDown:
                var last90Evt = new Last90BeforeDownEvent(stateChangeEvent, agentData);
                statusEvents.Last90BeforeDownEvents.Add(last90Evt);
                Add(statusEvents.Last90BeforeDownEventsBySrc, last90Evt.Src, last90Evt);
                break;
            case StateChange.Effect_45:
            case StateChange.Effect_51:
                EffectEvent? effectEvt = null;
                switch (stateChangeEvent.IsStateChange)
                {
                    case StateChange.Effect_45:
                        // End event, not supported for 45
                        if (stateChangeEvent.SkillID == 0)
                        {
                            return;
                        }
                        effectEvt = new EffectEventCBTS45(stateChangeEvent, agentData, metaDataEvents.EffectGUIDEventsByEffectID);
                        break;
                    case StateChange.Effect_51:
                        if (stateChangeEvent.SkillID == 0)
                        {
                            var endEvent = new EffectEndEventCBTS51(stateChangeEvent, agentData, statusEvents.EffectEventsByTrackingID);
                            return;
                        }
                        else
                        {
                            effectEvt = new EffectEventCBTS51(stateChangeEvent, agentData, metaDataEvents.EffectGUIDEventsByEffectID, statusEvents.EffectEventsByTrackingID);
                        }
                        break;
                    default:
                        throw new InvalidDataException("Invalid effect state change");
                }
#if !DEBUG
                if (effectEvt.OnNonStaticPlatform)
                {
                    break;
                }
#endif
                statusEvents.EffectEvents.Add(effectEvt);
                Add(statusEvents.EffectEventsBySrc, effectEvt.Src, effectEvt);
                Add(statusEvents.EffectEventsByEffectID, effectEvt.EffectID, effectEvt);
                if (effectEvt.IsAroundDst)
                {
                    Add(statusEvents.EffectEventsByDst!, effectEvt.Dst, effectEvt);
                }
                break;
            case StateChange.IDToGUID:
                if (stateChangeEvent.Build >= ArcDPSBuilds.FunctionalIDToGUIDEvents)
                {
                    switch (GetContentLocal((byte)stateChangeEvent.OverstackValue))
                    {
                        case ContentLocal.Effect:
                            var effectGUID = new EffectGUIDEvent(stateChangeEvent);
                            metaDataEvents.EffectGUIDEventsByEffectID[effectGUID.EffectID] = effectGUID;
                            metaDataEvents.EffectGUIDEventsByGUID[effectGUID.GUID] = effectGUID;
                            break;
                        case ContentLocal.Marker:
                            var markerGUID = new MarkerGUIDEvent(stateChangeEvent);
                            metaDataEvents.MarkerGUIDEventsByMarkerID[markerGUID.MarkerID] = markerGUID;
                            metaDataEvents.MarkerGUIDEventsByGUID[markerGUID.GUID] = markerGUID;
                            break;
                        case ContentLocal.Skill:
                            var skillGUID = new SkillGUIDEvent(stateChangeEvent);
                            metaDataEvents.SkillGUIDEventsBySkillID[skillGUID.SkillID] = skillGUID;
                            metaDataEvents.SkillGUIDEventsByGUID[skillGUID.GUID] = skillGUID;
                            break;
                        case ContentLocal.Species:
                            var speciesGUID = new SpeciesGUIDEvent(stateChangeEvent);
                            metaDataEvents.SpeciesGUIDEventsBySpeciesID[speciesGUID.SpeciesID] = speciesGUID;
                            metaDataEvents.SpeciesGUIDEventsByGUID[speciesGUID.GUID] = speciesGUID;
                            break;
                        case ContentLocal.Team:
                            var teamGUID = new TeamGUIDEvent(stateChangeEvent);
                            metaDataEvents.TeamGUIDEventsByTeamID[teamGUID.TeamID] = teamGUID;
                            metaDataEvents.TeamGUIDEventsByGUID[teamGUID.GUID] = teamGUID;
                            break;
                        case ContentLocal.Emote:
                            var emoteGUID = new EmoteGUIDEvent(stateChangeEvent);
                            metaDataEvents.EmoteGUIDEventsByEmoteID[emoteGUID.EmoteID] = emoteGUID;
                            metaDataEvents.EmoteGUIDEventsByGUID[emoteGUID.GUID] = emoteGUID;
                            break;
                        case ContentLocal.Transformation:
                            var transformationGUID = new TransformationGUIDEvent(stateChangeEvent);
                            metaDataEvents.TransformationGUIDEventsByTransformationID[transformationGUID.TransformationID] = transformationGUID;
                            metaDataEvents.TransformationGUIDEventsByGUID[transformationGUID.GUID] = transformationGUID;
                            break;
                        default:
                            break;
                    }
                }
                break;
            case StateChange.FractalScale:
                // Sanity check
                if (stateChangeEvent.SrcAgent == 0)
                {
                    break;
                }
                metaDataEvents.FractalScaleEvent = new FractalScaleEvent(stateChangeEvent);
                break;
            case StateChange.SquadMarker:
                var squadMarkerEvent = new SquadMarkerEvent(stateChangeEvent, agentData);
                if (squadMarkerEvent.IsEnd)
                {
                    // Find last marker of given index and set an end event on it
                    if (statusEvents.SquadMarkerEventsByIndex.TryGetValue(squadMarkerEvent.MarkerIndex, out var squadMarkers))
                    {
                        squadMarkers.LastOrDefault()?.SetEndTime(squadMarkerEvent.Time);
                    }
                    break;
                }
                else if (statusEvents.SquadMarkerEventsByIndex.TryGetValue(squadMarkerEvent.MarkerIndex, out var squadMarkers))
                {
                    SquadMarkerEvent? lastSquadMarker = squadMarkers.LastOrDefault();
                    if (lastSquadMarker != null)
                    {
                        // End previous if position has changed
                        if ((lastSquadMarker.Position - squadMarkerEvent.Position).Length() > 1e-6)
                        {
                            lastSquadMarker.SetEndTime(squadMarkerEvent.Time);
                        }
                        else
                            // Ignore current if last marker does not have an end set
                            if (lastSquadMarker.EndNotSet)
                            {
                                break;
                            }
                    }
                }
                Add(statusEvents.SquadMarkerEventsByIndex, squadMarkerEvent.MarkerIndex, squadMarkerEvent);
                break;
            case StateChange.Glider:
                var gliderEvent = new GliderEvent(stateChangeEvent, agentData);

                if (!gliderEvent.GliderDeployed && statusEvents.GliderEventsBySrc.TryGetValue(gliderEvent.Src, out var glidings))
                {
                    var last = glidings[^1];
                    if (last.GliderDeployed && last.SetGliderClosed(gliderEvent))
                    {
                        break;
                    }
                }
                Add(statusEvents.GliderEventsBySrc, gliderEvent.Src, gliderEvent);
                break;
            case StateChange.StunBreak:
                stunBreakEvents.Add(new StunBreakEvent(stateChangeEvent, agentData, skillData));
                break;
            case StateChange.MissileCreate:
                var missileEvent = new MissileEvent(stateChangeEvent, agentData, skillData);
                statusEvents.MissileEvents.Add(missileEvent);
                Add(statusEvents.MissileEventsBySrc, missileEvent.Src, missileEvent);
                Add(statusEvents.MissileEventsBySkillID, missileEvent.SkillID, missileEvent);
                var missileTrackingID = stateChangeEvent.Pad;
                Add(statusEvents.MissileEventsByTrackingID, missileTrackingID, missileEvent);
                break;
            case StateChange.MissileLaunch:
                var missileLaunchEvent = new MissileLaunchEvent(stateChangeEvent, agentData);
                var missileLaunchTrackingID = stateChangeEvent.Pad;
                if (statusEvents.MissileEventsByTrackingID.TryGetValue(missileLaunchTrackingID, out var missileEvents))
                {
                    MissileEvent? startEvent = missileEvents.LastOrDefault(x => x.Time <= missileLaunchEvent.Time);
                    if (startEvent != null)
                    {
                        startEvent.AddLaunchEvent(missileLaunchEvent);
                        if (missileLaunchEvent.HasTargetAgent)
                        {
                            Add(statusEvents.MissileLaunchEventsByDst, missileLaunchEvent.TargetedAgent, missileLaunchEvent);
                        }
                    }
                }
                break;
            case StateChange.MissileRemove:
                var missileRemoveEvent = new MissileRemoveEvent(stateChangeEvent, agentData);
                var missileRemoveTrackingID = stateChangeEvent.Pad;
                if (statusEvents.MissileEventsByTrackingID.TryGetValue(missileRemoveTrackingID, out missileEvents))
                {
                    MissileEvent? startEvent = missileEvents.LastOrDefault(x => x.Time <= missileRemoveEvent.Time);
                    if (startEvent != null)
                    {
                        startEvent.SetRemoveEvent(missileRemoveEvent);
                        if (missileRemoveEvent.DidHit)
                        {
                            Add(statusEvents.MissileDamagingEventsBySrc, missileRemoveEvent.DamagingAgent, startEvent);
                        }
                    }
                }
                break;
            case StateChange.EffectGroundCreate:
                var effectGroundEvt = new EffectEventGroundCreate(stateChangeEvent, agentData, metaDataEvents.EffectGUIDEventsByEffectID, statusEvents.GroundEffectEventsByTrackingID);
#if !DEBUG
                if (effectGroundEvt.OnNonStaticPlatform)
                {
                    break;
                }
#endif
                statusEvents.EffectEvents.Add(effectGroundEvt);
                Add(statusEvents.EffectEventsBySrc, effectGroundEvt.Src, effectGroundEvt);
                Add(statusEvents.EffectEventsByEffectID, effectGroundEvt.EffectID, effectGroundEvt);
                break;
            case StateChange.EffectGroundRemove:
                _ = new EffectEventGroundRemove(stateChangeEvent, agentData, statusEvents.GroundEffectEventsByTrackingID);
                break;
            case StateChange.EffectAgentCreate:
                var effectAgentEvt = new EffectEventAgentCreate(stateChangeEvent, agentData, metaDataEvents.EffectGUIDEventsByEffectID, statusEvents.AgentEffectEventsByTrackingID);
#if !DEBUG
                if (effectAgentEvt.OnNonStaticPlatform)
                {
                    break;
                }
#endif
                statusEvents.EffectEvents.Add(effectAgentEvt);
                Add(statusEvents.EffectEventsBySrc, effectAgentEvt.Src, effectAgentEvt);
                Add(statusEvents.EffectEventsByDst, effectAgentEvt.Dst, effectAgentEvt);
                Add(statusEvents.EffectEventsByEffectID, effectAgentEvt.EffectID, effectAgentEvt);
                break;
            case StateChange.EffectAgentRemove:
                _ = new EffectEventAgentRemove(stateChangeEvent, agentData, statusEvents.AgentEffectEventsByTrackingID);
                break;
            case StateChange.Transformation:
                var transformationEvent = new TransformationEvent(stateChangeEvent, agentData, metaDataEvents.TransformationGUIDEventsByTransformationID);
                if (transformationEvent.IsEnd)
                {
                    // Set end to transformation
                    if (statusEvents.TransformationEventsBySrc.TryGetValue(transformationEvent.Src, out var srcTransformations))
                    {
                        var last = srcTransformations.LastOrDefault();
                        last?.SetEndTime(transformationEvent.Time);
                    }
                }
                else
                {
                    if (statusEvents.TransformationEventsBySrc.TryGetValue(transformationEvent.Src, out var srcTransformations))
                    {
                        // sanity check
                        // A new transformation but the previous one did not get an end event, set it to end at new transformation time
                        var last = srcTransformations.LastOrDefault();
                        if (last != null && last.EndNotSet)
                        {
                            last.SetEndTime(transformationEvent.Time);
                        }
                    }
                    Add(statusEvents.TransformationEventsBySrc, transformationEvent.Src, transformationEvent);
                    Add(statusEvents.TransformationEventsByTransformationID, transformationEvent.TransformationID, transformationEvent);
                }
                break;
            case StateChange.WvWTeams:
                metaDataEvents.WvWTeamsEvent = new WvWTeamsEvent(stateChangeEvent);
                break;
            case StateChange.WvWObjectiveStatus:
                var wvwObjectiveStatus = new WvWObjectiveStatusEvent(stateChangeEvent);
                if (wvwObjectiveStatus.IsUnknown)
                {
                    break;
                }
                long key = (wvwObjectiveStatus.MapID << 16) + wvwObjectiveStatus.ObjectiveID;
                if (statusEvents.WvWObjectiveStatusEventsByKey.TryGetValue(key, out var existingStatus))
                {
                    existingStatus.AddOwners(wvwObjectiveStatus);
                }
                else
                {
                    statusEvents.WvWObjectiveStatusEventsByKey[key] = wvwObjectiveStatus;
                    statusEvents.WvWObjectiveStatusEvents.Add(wvwObjectiveStatus);
                }
                break;
            case StateChange.StealthChange:
                if (stateChangeEvent.DstAgent < 2) // 2 means unsupported, we ignore those
                {
                    var visEvt = new VisibilityEvent(stateChangeEvent, agentData);
                    if (statusEvents.VisibilityEventsBySrc.TryGetValue(visEvt.Src, out var visibilityEvents))
                    {
                        var lastVisibility = visibilityEvents[^1];
                        if (lastVisibility.Visible != visEvt.Visible)
                        {
                            visibilityEvents.Add(visEvt);
                        }
                    }
                    else
                    {
                        Add(statusEvents.VisibilityEventsBySrc, visEvt.Src, visEvt);
                    }
                }
                break;
            case StateChange.GadgetNameVisible:
                // Ignore for now
                break;
            case StateChange.GadgetAnimation:
                var gadgetAnimation = new GadgetAnimationEvent(stateChangeEvent, agentData);
                if (_gadgetAnimationEventsByGadget.TryGetValue(gadgetAnimation.Src, out var animations))
                {
                    var last = animations[^1];
                    last.SetNext(gadgetAnimation);
                }
                Add(_gadgetAnimationEventsByToken, gadgetAnimation.AnimationToken, gadgetAnimation);
                Add(_gadgetAnimationEventsByGadget, gadgetAnimation.Src, gadgetAnimation);
                break;
            case StateChange.EffectMissileCreate:
                // Ignore for now
                break;
            case StateChange.GadgetCaptureOutlineShow:
                var gadgetCaptureEvent = new GadgetCaptureEvent(stateChangeEvent, agentData);
                statusEvents.GadgetCaptureEvents.Add(gadgetCaptureEvent);
                if (statusEvents.GadgetCaptureEventsBySrc.TryGetValue(gadgetCaptureEvent.Src, out var gadgetCaptureShows))
                {
                    var last = gadgetCaptureShows[^1];
                    last.SetEnd(stateChangeEvent);
                }
                Add(statusEvents.GadgetCaptureEventsBySrc, gadgetCaptureEvent.Src, gadgetCaptureEvent);
                if (statusEvents.GadgetCapturePointCombatItemsBySrc.TryGetValue(gadgetCaptureEvent.Src, out var gadgetCapturePoints))
                {
                    foreach (var gadgetCapturePoint in gadgetCapturePoints)
                    {
                        gadgetCaptureEvent.AddPoint(gadgetCapturePoint);
                    }
                    statusEvents.GadgetCapturePointCombatItemsBySrc.Remove(gadgetCaptureEvent.Src);
                }
                break;
            case StateChange.GadgetCaptureSplitPercent:
                var progressingGadgetCapture = agentData.GetAgent(stateChangeEvent.SrcAgent, stateChangeEvent.Time);
                if (statusEvents.GadgetCaptureEventsBySrc.TryGetValue(progressingGadgetCapture, out var captureEventsToProgress))
                {
                    var last = captureEventsToProgress[^1];
                    last.AddProgress(stateChangeEvent);
                }
                break;
            case StateChange.GadgetCaptureOutlineHide:
                var removedGadgetCapture = agentData.GetAgent(stateChangeEvent.SrcAgent, stateChangeEvent.Time);
                if (statusEvents.GadgetCaptureEventsBySrc.TryGetValue(removedGadgetCapture, out var captureEventsToRemove))
                {
                    var last = captureEventsToRemove[^1];
                    last.SetEnd(stateChangeEvent);
                }
                break;
            case StateChange.GadgetCaptureOutlinePoint:
                var pointGadgetCapture = agentData.GetAgent(stateChangeEvent.SrcAgent, stateChangeEvent.Time);
                Add(statusEvents.GadgetCapturePointCombatItemsBySrc, pointGadgetCapture, stateChangeEvent);
                break;
            case StateChange.Tick:
                metaDataEvents.TickEvents.Add(new TickEvent(stateChangeEvent));
                break;
            case StateChange.Jump:
                var jumpEvent = new JumpEvent(stateChangeEvent, agentData);
                if (jumpEvent.OnLanding && statusEvents.JumpEventsBySrc.TryGetValue(jumpEvent.Src, out var jumps))
                {
                    var last = jumps[^1];
                    if (!last.OnLanding && last.SetLanding(jumpEvent))
                    {
                        break;
                    }
                }
                Add(statusEvents.JumpEventsBySrc, jumpEvent.Src, jumpEvent);
                break;
            case StateChange.GadgetModelInfo:
                var gadgetModelInfoEvent = new GadgetModelInfoEvent(stateChangeEvent, agentData);
                Add(statusEvents.GadgetModelInfoEventsBySrc, gadgetModelInfoEvent.Src, gadgetModelInfoEvent);
                Add(statusEvents.GadgetModelInfoEventsByModel, gadgetModelInfoEvent.Model, gadgetModelInfoEvent);
                Add(statusEvents.GadgetModelInfoEventsByPropID, gadgetModelInfoEvent.PropID, gadgetModelInfoEvent);
                break;
            case StateChange.FlyTo:
                var flyToEvent = new FlyToEvent(stateChangeEvent, agentData);
                if (flyToEvent.OnLanding && statusEvents.FlyToEventsBySrc.TryGetValue(flyToEvent.Src, out var flyTos))
                {
                    var last = flyTos[^1];
                    if (!last.OnLanding && last.SetLanding(flyToEvent))
                    {
                        break;
                    }
                }
                Add(statusEvents.FlyToEventsBySrc, flyToEvent.Src, flyToEvent);
                break;
            case StateChange.AgentInfo:
                var agentInfoAgent = agentData.GetAgent(stateChangeEvent.SrcAgent, stateChangeEvent.Time);
                switch (agentInfoAgent.Spec)
                {
                    case Spec.NPC:
                        var npcInfoEvent = new NPCInfoEvent(stateChangeEvent, agentData);
                        Add(_statusEvents.NPCInfoEventsBySrc, npcInfoEvent.Src, npcInfoEvent);
                        break;
                    case Spec.Gadget:
                        var gadgetInfoEvent = new GadgetInfoEvent(stateChangeEvent, agentData);
                        Add(_statusEvents.GadgetInfoEventsBySrc, gadgetInfoEvent.Src, gadgetInfoEvent);
                        break;
                }
                break;
            case StateChange.PvPScoreUpdate:
                var pvpScoreUpdate = new PvPScoreUpdateEvent(stateChangeEvent);
                _statusEvents.PvPScoreUpdateEvents.Add(pvpScoreUpdate);
                Add(_statusEvents.PvPScoreUpdateEventsByTeamID, pvpScoreUpdate.TeamID, pvpScoreUpdate);
                break;
            case StateChange.AnimationSpeed:
                var animationSpeed = new AnimationSpeedEvent(stateChangeEvent, agentData);
                Add(_statusEvents.AnimationSpeedEventsBySrc, animationSpeed.Src, animationSpeed);
                break;
            default:
                break;
        }
    }

    internal static void AddBuffApplyEvent(CombatItem buffEvent, List<BuffEvent> buffEvents, AgentData agentData, SkillData skillData)
    {
        if (buffEvent.Build >= ArcDPSBuilds.BuffAppliesAndRemovesAsStateChanges)
        {
            if (buffEvent.IsStateChange == StateChange.BuffChange)
            {
                buffEvents.Add(new BuffExtensionEvent(buffEvent, agentData, skillData));
            }
            else
            {
                buffEvents.Add(new BuffApplyEvent(buffEvent, agentData, skillData));
            }
        }
        else
        {
            if (buffEvent.IsOffcycle > 0)
            {
                var extensionEvent = new BuffExtensionEvent(buffEvent, agentData, skillData);
                if (buffEvent.Build > ArcDPSBuilds.BuffExtensionBroken || extensionEvent.ExtendedDuration > 0)
                {
                    buffEvents.Add(extensionEvent);
                }
            }
            else
            {
                buffEvents.Add(new BuffApplyEvent(buffEvent, agentData, skillData));
            }
        }
    }

    internal static void AddBuffRemoveEvent(CombatItem buffEvent, List<BuffEvent> buffEvents, AgentData agentData, SkillData skillData)
    {
        if (buffEvent.Build >= ArcDPSBuilds.BuffAppliesAndRemovesAsStateChanges)
        {
            if (buffEvent.IsStateChange == StateChange.BuffRemoveAll)
            {
                buffEvents.Add(new BuffRemoveAllEvent(buffEvent, agentData, skillData));
            }
            else
            {
                switch (buffEvent.IsBuffRemove)
                {
                    case BuffRemove.Single:
                        buffEvents.Add(new BuffRemoveSingleEvent(buffEvent, agentData, skillData));
                        break;
                    case BuffRemove.Manual:
                        buffEvents.Add(new BuffRemoveManualEvent(buffEvent, agentData, skillData));
                        break;
                }
            }
        }
        else
        {
            switch (buffEvent.IsBuffRemove)
            {
                case BuffRemove.Single:
                    buffEvents.Add(new BuffRemoveSingleEvent(buffEvent, agentData, skillData));
                    break;
                case BuffRemove.All:
                    buffEvents.Add(new BuffRemoveAllEvent(buffEvent, agentData, skillData));
                    break;
                case BuffRemove.Manual:
                    buffEvents.Add(new BuffRemoveManualEvent(buffEvent, agentData, skillData));
                    break;
            }
        }
    }

    private static AnimatedCastEvent CreateAnimatedCastEvent(CombatItem? startItem, AgentData agentData, SkillData skillData, LogData logData, CombatItem? endItem, long id, IReadOnlyDictionary<long, EmoteGUIDEvent> emoteGUIDict)
    {
        if ((startItem ?? endItem)?.Build < ArcDPSBuilds.EmoteAndGadgetInteractionAdded)
        {
            return new AnimatedSkillCastEvent(startItem, agentData, skillData, endItem, logData.EvtcLogEnd);
        }
        return id switch
        {
            SkillIDs.ArcDPSEmote => new EmoteEvent(startItem, agentData, skillData, endItem, logData.EvtcLogEnd, emoteGUIDict),
            SkillIDs.ArcDPSGenericGadgetInteract => new GadgetInteractEvent(startItem, agentData, skillData, endItem, logData.EvtcLogEnd),
            SkillIDs.ArcDPSPickUp => new BundlePickUpEvent(startItem, agentData, skillData, endItem, logData.EvtcLogEnd),
            _ => new AnimatedSkillCastEvent(startItem, agentData, skillData, endItem, logData.EvtcLogEnd),
        };
    }

    internal static List<AnimatedCastEvent> CreateCastEvents(Dictionary<ulong, List<CombatItem>> castEventsBySrcAgent, AgentData agentData, SkillData skillData, LogData logData, IReadOnlyDictionary<long, EmoteGUIDEvent> emoteGUIDict)
    {
        using var _t = new AutoTrace("CreateCastEvents");
        //TODO_PERF(Rennorb)
        var res = new List<AnimatedCastEvent>();
        foreach (var castEvents in castEventsBySrcAgent.Values)
        {
            var resBySrcAgent = new List<AnimatedCastEvent>();
            foreach (var castEventsBySkillID in castEvents.GroupBy(x => (long)x.SkillID))
            {
                var resBySrcAgentBySkillID = new List<AnimatedCastEvent>();
                CombatItem? startItem = null;
                var skillID = castEventsBySkillID.Key;
                foreach (CombatItem c in castEventsBySkillID)
                {
                    if (c.IsStartCastEvent())
                    {
                        // missing end
                        if (startItem != null)
                        {
                            resBySrcAgentBySkillID.Add(CreateAnimatedCastEvent(startItem, agentData, skillData, logData, null, skillID, emoteGUIDict));
                        }
                        startItem = c;
                    }
                    else if (c.IsEndCastEvent())
                    {
                        if (startItem != null && startItem.SkillID == c.SkillID)
                        {
                            resBySrcAgentBySkillID.Add(CreateAnimatedCastEvent(startItem, agentData, skillData, logData, c, skillID, emoteGUIDict));
                            startItem = null;
                        }
                        // missing start
                        else
                        {
                            var toCheck = CreateAnimatedCastEvent(null, agentData, skillData, logData, c, skillID, emoteGUIDict);
                            // we are only interested in animations started before log starts
                            if (toCheck.Time < logData.EvtcLogStart)
                            {
                                resBySrcAgentBySkillID.Add(toCheck);
                            }
                        }
                    }
                }

                // missing end
                if (startItem != null)
                {
                    resBySrcAgentBySkillID.Add(CreateAnimatedCastEvent(startItem, agentData, skillData, logData, null, skillID, emoteGUIDict));
                }
                resBySrcAgentBySkillID.RemoveAll(x => x.Caster.IsPlayer && x.ActualDuration <= 1);
                resBySrcAgent.AddRange(resBySrcAgentBySkillID);
            }
            resBySrcAgent.SortByTime();

            // sanitize
            for (int i = 0; i < resBySrcAgent.Count - 1; i++)
            {
                resBySrcAgent[i].CutAt(resBySrcAgent[i + 1].Time + ServerDelayConstant);
            }
            res.AddRange(resBySrcAgent);
        }
        res.SortByTime();
        return res;
    }

    private static void AddNonDamageDamageEvent(CombatItem damageEvent, DamageResult result,
        List<HealthDamageEvent> hpDamage, List<BreakbarDamageEvent> brkBarDamage,
        List<BreakbarRecoveryEvent> brkBarRecovered, List<CrowdControlEvent> crowdControlEvents,
        List<StunBreakEvent> stunBreakEvents,
        AgentData agentData, SkillData skillData)
    {
        switch (result)
        {
            case DamageResult.BreakbarDamage:
                var brkChange = new BreakbarChangeEvent(damageEvent, agentData, skillData);
                // Change from unknown with generic id is recovery when positive, soft cc will cause negative values to appear
                if (brkChange.SkillID == skillData.GenericBreakbarID && brkChange.From.IsUnknown)
                {
                    brkBarRecovered.Add(new BreakbarRecoveryEvent(damageEvent, agentData, skillData));
                }
                else
                {
                    brkBarDamage.Add(new BreakbarDamageEvent(damageEvent, agentData, skillData));
                }
                break;
            case DamageResult.CrowdControl:
                crowdControlEvents.Add(new CrowdControlEvent(damageEvent, agentData, skillData));
                break;
            case DamageResult.Interrupt:
            case DamageResult.KillingBlow:
            case DamageResult.Downed:
                hpDamage.Add(new NoDamageHealthDamageEvent(damageEvent, agentData, skillData, result));
                break;
        }
    }

    internal static void AddDirectDamageEvent(CombatItem damageEvent, List<HealthDamageEvent> hpDamage, List<BreakbarDamageEvent> brkBarDamage,
        List<BreakbarRecoveryEvent> brkBarRecovered, List<CrowdControlEvent> crowdControlEvents,
        List<StunBreakEvent> stunBreakEvents,
        AgentData agentData, SkillData skillData)
    {
        DamageResult result = GetDamageResult(damageEvent.Result);
        switch (result)
        {
            case DamageResult.BreakbarDamage:
            case DamageResult.CrowdControl:
            case DamageResult.Interrupt:
            case DamageResult.KillingBlow:
            case DamageResult.Downed:
                AddNonDamageDamageEvent(damageEvent, result, hpDamage, brkBarDamage, brkBarRecovered, crowdControlEvents, stunBreakEvents, agentData, skillData);
                break;
            case DamageResult.DirectNormal:
            case DamageResult.DirectCrit:
            case DamageResult.DirectGlance:
            case DamageResult.DirectBlock:
            case DamageResult.DirectEvade:
            case DamageResult.DirectOrBuffAbsorb:
            case DamageResult.DirectBlind:
            case DamageResult.DirectOrBuffInvert:
                hpDamage.Add(new DirectHealthDamageEvent(damageEvent, agentData, skillData, result));
                break;
            default:
                break;
        }
    }

    internal static void AddBuffDamageDamageEvent(CombatItem damageEvent, List<HealthDamageEvent> hpDamage, List<BreakbarDamageEvent> brkBarDamage,
        List<BreakbarRecoveryEvent> brkBarRecovered, List<CrowdControlEvent> crowdControlEvents,
        List<StunBreakEvent> stunBreakEvents,
        AgentData agentData, SkillData skillData)
    {
        if (damageEvent.Build >= ArcDPSBuilds.ResultEnumRework)
        {
            DamageResult result = GetDamageResult(damageEvent.Result);
            switch (result)
            {
                case DamageResult.BreakbarDamage:
                case DamageResult.CrowdControl:
                case DamageResult.Interrupt:
                case DamageResult.KillingBlow:
                case DamageResult.Downed:
                    AddNonDamageDamageEvent(damageEvent, result, hpDamage, brkBarDamage, brkBarRecovered, crowdControlEvents, stunBreakEvents, agentData, skillData);
                    break;
                case DamageResult.BuffNotCycle:
                case DamageResult.BuffCycle:
                case DamageResult.BuffNotCycle_DamageToSourceOnHit:
                case DamageResult.BuffNotCycle_DamageToTargetOnHit:
                case DamageResult.BuffNotCycle_DamageToTargetOnStackRemove:
                case DamageResult.DirectOrBuffAbsorb:
                case DamageResult.DirectOrBuffInvert:
                    hpDamage.Add(new NonDirectHealthDamageEvent(damageEvent, agentData, skillData, result));
                    break;
                default:
                    break;
            }
        }
        else
        {
            ConditionResult result = GetConditionResult(damageEvent.Result);
            switch (result)
            {
                case ConditionResult.Unknown:
                    break;
                default:
                    hpDamage.Add(new NonDirectHealthDamageEvent(damageEvent, agentData, skillData, result));
                    break;
            }
        }
    }

}
