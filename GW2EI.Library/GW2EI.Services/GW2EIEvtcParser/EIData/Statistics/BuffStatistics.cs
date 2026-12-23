using static GW2EIEvtcParser.EIData.Buff;

namespace GW2EIEvtcParser.EIData;


public class BuffStatistics
{
    public double Uptime { get; internal set; }
    public double Presence { get; internal set; }
    public double Generation { get; internal set; }
    public double GenerationPresence { get; internal set; }
    public double Overstack { get; internal set; }
    public double Wasted { get; internal set; }
    public double UnknownExtended { get; internal set; }
    public double ByExtension { get; internal set; }
    public double Extended { get; internal set; }

    internal static (Dictionary<long, BuffStatistics> Buffs, Dictionary<long, BuffStatistics> ActiveBuffs) GetBuffsForPlayers(IEnumerable<Player> players, ParsedEvtcLog log, SingleActor srcActor, long start, long end)
    {
        long phaseDuration = end - start;
        var srcAgentItem = srcActor.AgentItem;
        //TODO_PERF(Rennorb): find complexity
        var buffDistributionPerPlayer = new Dictionary<Player, BuffDistribution>();
        var playerCount = 0;
        foreach (Player p in players)
        {
            if (!p.InAwareTimes(start, end))
            {
                continue;
            }
            buffDistributionPerPlayer[p] = p.GetBuffDistribution(log, start, end);
            playerCount++;
        }

        var buffsToTrack = new HashSet<Buff>(buffDistributionPerPlayer.SelectMany(x => x.Value.BuffIDs).Select(x => log.Buffs.BuffsByIDs[x]));

        var buffs = new Dictionary<long, BuffStatistics>();
        var activeBuffs = new Dictionary<long, BuffStatistics>();

        foreach (Buff boon in buffsToTrack)
        {
            double totalGeneration = 0;
            double totalGenerationPresence = 0;
            double totalOverstack = 0;
            double totalWasted = 0;
            double totalUnknownExtension = 0;
            double totalExtension = 0;
            double totalExtended = 0;

            double totalActiveGeneration = 0;
            double totalActiveGenerationPresence = 0;
            double totalActiveOverstack = 0;
            double totalActiveWasted = 0;
            double totalActiveUnknownExtension = 0;
            double totalActiveExtension = 0;
            double totalActiveExtended = 0;
            bool hasGeneration = false;
            int activePlayerCount = 0;
            int fullActivePlayerCount = 0;

            foreach (KeyValuePair<Player, BuffDistribution> buffDistributionByPlayer in buffDistributionPerPlayer)
            {
                BuffDistribution buffDistribution = buffDistributionByPlayer.Value;
                long playerActiveDuration = buffDistributionByPlayer.Key.GetActiveDuration(log, start, end);
                if (buffDistribution.HasBuffID(boon.ID))
                {
                    hasGeneration = hasGeneration || buffDistribution.HasSrc(boon.ID, srcAgentItem);
                    double generation = buffDistribution.GetGeneration(boon.ID, srcAgentItem);
                    double generationPresence = 0;
                    if (boon.Type == BuffType.Intensity && buffDistributionByPlayer.Key.GetBuffPresence(log, start, end, srcActor).TryGetValue(boon.ID, out var value))
                    {
                        generationPresence = value;
                    }
                    double overstack = buffDistribution.GetOverstack(boon.ID, srcAgentItem);
                    double wasted = buffDistribution.GetWaste(boon.ID, srcAgentItem);
                    double unknownExtension = buffDistribution.GetUnknownExtension(boon.ID, srcAgentItem);
                    double extension = buffDistribution.GetExtension(boon.ID, srcAgentItem);
                    double extended = buffDistribution.GetExtended(boon.ID, srcAgentItem);

                    totalGeneration += generation;
                    totalGenerationPresence += generationPresence;
                    totalOverstack += overstack;
                    totalWasted += wasted;
                    totalUnknownExtension += unknownExtension;
                    totalExtension += extension;
                    totalExtended += extended;
                    if (playerActiveDuration > 0)
                    {
                        activePlayerCount++;
                        if (playerActiveDuration == phaseDuration)
                        {
                            fullActivePlayerCount++;
                        }
                        totalActiveGeneration += generation / playerActiveDuration;
                        totalActiveGenerationPresence += generationPresence / playerActiveDuration;
                        totalActiveOverstack += overstack / playerActiveDuration;
                        totalActiveWasted += wasted / playerActiveDuration;
                        totalActiveUnknownExtension += unknownExtension / playerActiveDuration;
                        totalActiveExtension += extension / playerActiveDuration;
                        totalActiveExtended += extended / playerActiveDuration;
                    }
                }
            }
            bool doActive = fullActivePlayerCount != playerCount;
            if (hasGeneration)
            {
                totalGeneration /= phaseDuration;
                totalGenerationPresence /= phaseDuration;
                totalOverstack /= phaseDuration;
                totalWasted /= phaseDuration;
                totalUnknownExtension /= phaseDuration;
                totalExtension /= phaseDuration;
                totalExtended /= phaseDuration;

                var uptime = new BuffStatistics();
                var uptimeActive = doActive ? new BuffStatistics() : uptime;
                if (boon.Type == BuffType.Duration)
                {
                    uptime.Generation = Math.Round(100.0 * totalGeneration / playerCount, ParserHelper.BuffDigit);
                    uptime.Overstack = Math.Round(100.0 * (totalOverstack + totalGeneration) / playerCount, ParserHelper.BuffDigit);
                    uptime.Wasted = Math.Round(100.0 * (totalWasted) / playerCount, ParserHelper.BuffDigit);
                    uptime.UnknownExtended = Math.Round(100.0 * (totalUnknownExtension) / playerCount, ParserHelper.BuffDigit);
                    uptime.ByExtension = Math.Round(100.0 * (totalExtension) / playerCount, ParserHelper.BuffDigit);
                    uptime.Extended = Math.Round(100.0 * (totalExtended) / playerCount, ParserHelper.BuffDigit);
                    //
                    if (doActive && activePlayerCount > 0)
                    {
                        uptimeActive.Generation = Math.Round(100.0 * totalActiveGeneration / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.Overstack = Math.Round(100.0 * (totalActiveOverstack + totalActiveGeneration) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.Wasted = Math.Round(100.0 * (totalActiveWasted) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.UnknownExtended = Math.Round(100.0 * (totalActiveUnknownExtension) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.ByExtension = Math.Round(100.0 * (totalActiveExtension) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.Extended = Math.Round(100.0 * (totalActiveExtended) / activePlayerCount, ParserHelper.BuffDigit);
                    }
                }
                else if (boon.Type == BuffType.Intensity)
                {
                    uptime.Generation = Math.Round(totalGeneration / playerCount, ParserHelper.BuffDigit);
                    uptime.GenerationPresence = Math.Round(100.0 * totalGenerationPresence / playerCount, ParserHelper.BuffDigit);
                    uptime.Overstack = Math.Round((totalOverstack + totalGeneration) / playerCount, ParserHelper.BuffDigit);
                    uptime.Wasted = Math.Round((totalWasted) / playerCount, ParserHelper.BuffDigit);
                    uptime.UnknownExtended = Math.Round((totalUnknownExtension) / playerCount, ParserHelper.BuffDigit);
                    uptime.ByExtension = Math.Round((totalExtension) / playerCount, ParserHelper.BuffDigit);
                    uptime.Extended = Math.Round((totalExtended) / playerCount, ParserHelper.BuffDigit);
                    //
                    if (doActive && activePlayerCount > 0)
                    {
                        uptimeActive.Generation = Math.Round(totalActiveGeneration / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.GenerationPresence = Math.Round(100.0 * totalActiveGenerationPresence / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.Overstack = Math.Round((totalActiveOverstack + totalActiveGeneration) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.Wasted = Math.Round((totalActiveWasted) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.UnknownExtended = Math.Round((totalActiveUnknownExtension) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.ByExtension = Math.Round((totalActiveExtension) / activePlayerCount, ParserHelper.BuffDigit);
                        uptimeActive.Extended = Math.Round((totalActiveExtended) / activePlayerCount, ParserHelper.BuffDigit);
                    }
                }
                buffs[boon.ID] = uptime;
                activeBuffs[boon.ID] = uptimeActive;
            }
        }

        return (buffs, activeBuffs);
    }


    internal static (Dictionary<long, BuffStatistics> Buffs, Dictionary<long, BuffStatistics> ActiveBuffs) GetBuffsForSelf(ParsedEvtcLog log, SingleActor dstActor, long start, long end)
    {
        var buffs = new Dictionary<long, BuffStatistics>();
        var activeBuffs = new Dictionary<long, BuffStatistics>();

        BuffDistribution buffDistribution = dstActor.GetBuffDistribution(log, start, end);
        IReadOnlyDictionary<long, long> buffPresence = dstActor.GetBuffPresence(log, start, end);
        IReadOnlyDictionary<long, long> buffPresenceBy = dstActor.GetBuffPresence(log, start, end, dstActor);

        long phaseDuration = end - start;
        long playerActiveDuration = dstActor.GetActiveDuration(log, start, end);
        bool doActive = phaseDuration != playerActiveDuration;

        foreach (Buff buff in dstActor.GetTrackedBuffs(log))
        {
            if (buffDistribution.HasBuffID(buff.ID))
            {
                var uptime = new BuffStatistics();
                var uptimeActive = doActive ? new BuffStatistics() : uptime;
                buffs[buff.ID] = uptime;
                activeBuffs[buff.ID] = uptimeActive;
                double generationValue = buffDistribution.GetGeneration(buff.ID, dstActor.AgentItem);
                double uptimeValue = buffDistribution.GetUptime(buff.ID);
                double overstackValue = buffDistribution.GetOverstack(buff.ID, dstActor.AgentItem);
                double wasteValue = buffDistribution.GetWaste(buff.ID, dstActor.AgentItem);
                double unknownExtensionValue = buffDistribution.GetUnknownExtension(buff.ID, dstActor.AgentItem);
                double extensionValue = buffDistribution.GetExtension(buff.ID, dstActor.AgentItem);
                double extendedValue = buffDistribution.GetExtended(buff.ID, dstActor.AgentItem);
                if (buff.Type == BuffType.Duration)
                {
                    uptime.Uptime = Math.Round(100.0 * uptimeValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Generation = Math.Round(100.0 * generationValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Overstack = Math.Round(100.0 * (overstackValue + generationValue) / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Wasted = Math.Round(100.0 * wasteValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.UnknownExtended = Math.Round(100.0 * unknownExtensionValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.ByExtension = Math.Round(100.0 * extensionValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Extended = Math.Round(100.0 * extendedValue / phaseDuration, ParserHelper.BuffDigit);
                    //
                    if (doActive && playerActiveDuration > 0)
                    {
                        uptimeActive.Uptime = Math.Round(100.0 * uptimeValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Generation = Math.Round(100.0 * generationValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Overstack = Math.Round(100.0 * (overstackValue + generationValue) / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Wasted = Math.Round(100.0 * wasteValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.UnknownExtended = Math.Round(100.0 * unknownExtensionValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.ByExtension = Math.Round(100.0 * extensionValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Extended = Math.Round(100.0 * extendedValue / playerActiveDuration, ParserHelper.BuffDigit);

                    }
                }
                else if (buff.Type == BuffType.Intensity)
                {
                    uptime.Uptime = Math.Round(uptimeValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Generation = Math.Round(generationValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Overstack = Math.Round((overstackValue + generationValue) / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Wasted = Math.Round(wasteValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.UnknownExtended = Math.Round(unknownExtensionValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.ByExtension = Math.Round(extensionValue / phaseDuration, ParserHelper.BuffDigit);
                    uptime.Extended = Math.Round(extendedValue / phaseDuration, ParserHelper.BuffDigit);
                    //
                    if (doActive && playerActiveDuration > 0)
                    {
                        uptimeActive.Uptime = Math.Round(uptimeValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Generation = Math.Round(generationValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Overstack = Math.Round((overstackValue + generationValue) / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Wasted = Math.Round(wasteValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.UnknownExtended = Math.Round(unknownExtensionValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.ByExtension = Math.Round(extensionValue / playerActiveDuration, ParserHelper.BuffDigit);
                        uptimeActive.Extended = Math.Round(extendedValue / playerActiveDuration, ParserHelper.BuffDigit);

                    }
                    //
                    if (buffPresence.TryGetValue(buff.ID, out long presenceValueBoon))
                    {
                        uptime.Presence = Math.Round(100.0 * presenceValueBoon / phaseDuration, ParserHelper.BuffDigit);
                        //
                        if (doActive && playerActiveDuration > 0)
                        {
                            uptimeActive.Presence = Math.Round(100.0 * presenceValueBoon / playerActiveDuration, ParserHelper.BuffDigit);
                        }
                    }
                    if (buffPresenceBy.TryGetValue(buff.ID, out long presenceValueByBoon))
                    {
                        uptime.GenerationPresence = Math.Round(100.0 * presenceValueByBoon / phaseDuration, ParserHelper.BuffDigit);
                        //
                        if (doActive && playerActiveDuration > 0)
                        {
                            uptimeActive.GenerationPresence = Math.Round(100.0 * presenceValueByBoon / playerActiveDuration, ParserHelper.BuffDigit);
                        }
                    }
                }
                buffs[buff.ID] = uptime;
                activeBuffs[buff.ID] = playerActiveDuration == phaseDuration ? uptime : uptimeActive;
            }
        }
        return (buffs, activeBuffs);
    }

}
