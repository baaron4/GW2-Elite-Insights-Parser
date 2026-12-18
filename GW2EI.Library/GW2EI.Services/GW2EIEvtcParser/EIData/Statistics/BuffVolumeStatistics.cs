using System.Text;
using GW2EIEvtcParser.ParsedData;
using static GW2EIEvtcParser.EIData.Buff;

namespace GW2EIEvtcParser.EIData;


public class BuffVolumeStatistics
{
    public double Incoming { get; internal set; }
    public double IncomingByExtension { get; internal set; }
    public double IncomingByUnknownExtension { get; internal set; }
    public double Outgoing { get; internal set; }
    public double OutgoingByExtension { get; internal set; }

    internal static (Dictionary<long, BuffVolumeStatistics> Volumes, Dictionary<long, BuffVolumeStatistics> ActiveVolumes) GetBuffVolumesForPlayers(IEnumerable<Player> playerList, ParsedEvtcLog log, SingleActor srcActor, long start, long end)
    {
        long maxApplyPerEvent = ParserHelper.MaxApplyDurationPerBuffApplyEventForVolumeStats(log);
        long maxApplyPerLog = ParserHelper.MaxApplyDurationForVolumeStats(log);

        long phaseDuration = end - start;

        var buffsToTrack = new HashSet<Buff>();
        var playerCount = 0;
        var playersToUse = playerList.Where(x => x.InAwareTimes(start, end)).ToList();
        foreach (Player p in playersToUse)
        {
            buffsToTrack.UnionWith(p.GetTrackedBuffs(log));
            playerCount++;
        }

        //TODO_PERF(Rennorb)
        var buffs = new Dictionary<long, BuffVolumeStatistics>();
        var activeBuffs = new Dictionary<long, BuffVolumeStatistics>();

        foreach (Buff buff in buffsToTrack)
        {
            double totalOutgoing = 0;
            double totalOutgoingByExtension = 0;
            //
            double totalActiveOutgoing = 0;
            double totalActiveOutgoingByExtension = 0;
            int activePlayerCount = 0;
            int fullActivePlayerCount = 0;
            long activePlayersWeight = 0;
            foreach (Player p in playersToUse)
            {
                long playerActiveDuration = p.GetActiveDuration(log, start, end);
                if (playerActiveDuration > 0)
                {
                    activePlayerCount++;
                    if (playerActiveDuration == phaseDuration)
                    {
                        fullActivePlayerCount++;
                    }
                    activePlayersWeight += playerActiveDuration;
                }
                foreach (BuffEvent abae in p.GetBuffApplyEventsOnByID(log, start, end, buff.ID, srcActor))
                {
                    if (abae is BuffApplyEvent bae)
                    {
                        long duration = Math.Min(bae.AppliedDuration, maxApplyPerEvent);
                        totalOutgoing += duration;
                        if (playerActiveDuration > 0)
                        {
                            totalActiveOutgoing += (double)duration / playerActiveDuration;
                        }
                    }
                    if (abae is BuffExtensionEvent bee)
                    {
                        totalOutgoingByExtension += bee.ExtendedDuration;
                        if (playerActiveDuration > 0)
                        {
                            totalActiveOutgoingByExtension += (double)bee.ExtendedDuration / playerActiveDuration;
                        }
                    }
                }
            }
            totalOutgoing += totalOutgoingByExtension;
            totalOutgoing = Math.Min(totalOutgoing, maxApplyPerLog);
            totalActiveOutgoing += totalActiveOutgoingByExtension;
            // Approx, just to keep things in line
            totalActiveOutgoing = Math.Min(activePlayersWeight * totalActiveOutgoing, maxApplyPerLog) / Math.Max(activePlayersWeight, 1e-6);

            bool doActive = fullActivePlayerCount != playerCount;

            totalOutgoing /= phaseDuration;
            totalOutgoingByExtension /= phaseDuration;

            //TODO_PERF(Rennorb)
            var uptime = new BuffVolumeStatistics();
            var uptimeActive = doActive ? new BuffVolumeStatistics() : uptime;
            buffs[buff.ID] = uptime;
            activeBuffs[buff.ID] = uptimeActive;
            if (buff.Type == BuffType.Duration)
            {
                uptime.Outgoing = Math.Round(100.0 * totalOutgoing / playerCount, ParserHelper.BuffDigit);
                uptime.OutgoingByExtension = Math.Round(100.0 * (totalOutgoingByExtension) / playerCount, ParserHelper.BuffDigit);
                //
                if (doActive && activePlayerCount > 0)
                {
                    uptimeActive.Outgoing = Math.Round(100.0 * totalActiveOutgoing / activePlayerCount, ParserHelper.BuffDigit);
                    uptimeActive.OutgoingByExtension = Math.Round(100.0 * (totalActiveOutgoingByExtension) / activePlayerCount, ParserHelper.BuffDigit);
                }
            }
            else if (buff.Type == BuffType.Intensity)
            {
                uptime.Outgoing = Math.Round(totalOutgoing / playerCount, ParserHelper.BuffDigit);
                uptime.OutgoingByExtension = Math.Round((totalOutgoingByExtension) / playerCount, ParserHelper.BuffDigit);
                //
                if (doActive && activePlayerCount > 0)
                {
                    uptimeActive.Outgoing = Math.Round(totalActiveOutgoing / activePlayerCount, ParserHelper.BuffDigit);
                    uptimeActive.OutgoingByExtension = Math.Round((totalActiveOutgoingByExtension) / activePlayerCount, ParserHelper.BuffDigit);
                }
            }
        }

        return (buffs, activeBuffs);
    }


    internal static (Dictionary<long, BuffVolumeStatistics> Volumes, Dictionary<long, BuffVolumeStatistics> ActiveVolumes) GetBuffVolumesForSelf(ParsedEvtcLog log, SingleActor dstActor, long start, long end)
    {
        long maxApplyPerEvent = ParserHelper.MaxApplyDurationPerBuffApplyEventForVolumeStats(log);
        long maxApplyPerLog = ParserHelper.MaxApplyDurationForVolumeStats(log);

        var buffs = new Dictionary<long, BuffVolumeStatistics>();
        var activeBuffs = new Dictionary<long, BuffVolumeStatistics>();

        long phaseDuration = end - start;
        long playerActiveDuration = dstActor.GetActiveDuration(log, start, end);
        bool doActive = phaseDuration != playerActiveDuration;
        foreach (Buff buff in dstActor.GetTrackedBuffs(log))
        {

            double totalIncoming = 0;
            double totalIncomingByExtension = 0;
            double totalIncomingByUnknownExtension = 0;
            double totalOutgoing = 0;
            double totalOutgoingByExtension = 0;
            //
            double totalActiveIncoming = 0;
            double totalActiveIncomingByExtension = 0;
            double totalActiveIncomingByUnknownExtension = 0;
            double totalActiveOutgoing = 0;
            double totalActiveOutgoingByExtension = 0;
            foreach (BuffEvent abae in dstActor.GetBuffApplyEventsOnByID(log, start, end, buff.ID, null))
            {
                if (abae is BuffApplyEvent bae)
                {
                    long duration = Math.Min(bae.AppliedDuration, maxApplyPerEvent);
                    if (abae.CreditedBy.Is(dstActor.AgentItem))
                    {
                        totalOutgoing += duration;
                    }
                    totalIncoming += duration;
                }
                if (abae is BuffExtensionEvent bee)
                {
                    if (abae.CreditedBy.Is(dstActor.AgentItem))
                    {
                        totalOutgoingByExtension += bee.ExtendedDuration;
                    }
                    totalIncomingByExtension += bee.ExtendedDuration;
                    if (abae.CreditedBy.IsUnknown)
                    {
                        totalIncomingByUnknownExtension += bee.ExtendedDuration;
                    }
                }
            }
            totalIncoming += totalIncomingByExtension;
            totalIncoming = Math.Min(totalIncoming, maxApplyPerLog);
            totalOutgoing += totalOutgoingByExtension;
            totalOutgoing = Math.Min(totalOutgoing, maxApplyPerLog);

            if (doActive && playerActiveDuration > 0)
            {
                totalActiveIncoming = totalIncoming / playerActiveDuration;
                totalActiveOutgoing = totalOutgoing / playerActiveDuration;
                totalActiveIncomingByExtension = totalIncomingByExtension / playerActiveDuration;
                totalActiveIncomingByUnknownExtension = totalIncomingByUnknownExtension / playerActiveDuration;
                totalActiveOutgoingByExtension = totalOutgoingByExtension / playerActiveDuration;
            }

            totalIncoming /= phaseDuration;
            totalIncomingByExtension /= phaseDuration;
            totalIncomingByUnknownExtension /= phaseDuration;
            totalOutgoing /= phaseDuration;
            totalOutgoingByExtension /= phaseDuration;

            var uptime = new BuffVolumeStatistics();
            var uptimeActive = doActive ? new BuffVolumeStatistics() : uptime;
            buffs[buff.ID] = uptime;
            activeBuffs[buff.ID] = uptimeActive;
            if (buff.Type == BuffType.Duration)
            {
                uptime.Incoming = Math.Round(100.0 * totalIncoming, ParserHelper.BuffDigit);
                uptime.IncomingByExtension = Math.Round(100.0 * totalIncomingByExtension, ParserHelper.BuffDigit);
                uptime.IncomingByUnknownExtension = Math.Round(100.0 * totalIncomingByUnknownExtension, ParserHelper.BuffDigit);
                uptime.Outgoing = Math.Round(100.0 * totalOutgoing, ParserHelper.BuffDigit);
                uptime.OutgoingByExtension = Math.Round(100.0 * (totalOutgoingByExtension), ParserHelper.BuffDigit);
                //
                if (doActive && playerActiveDuration > 0)
                {
                    uptimeActive.Incoming = Math.Round(100.0 * totalActiveIncoming, ParserHelper.BuffDigit);
                    uptimeActive.IncomingByExtension = Math.Round(100.0 * totalActiveIncomingByExtension, ParserHelper.BuffDigit);
                    uptimeActive.IncomingByUnknownExtension = Math.Round(100.0 * totalActiveIncomingByUnknownExtension, ParserHelper.BuffDigit);
                    uptimeActive.Outgoing = Math.Round(100.0 * totalActiveOutgoing, ParserHelper.BuffDigit);
                    uptimeActive.OutgoingByExtension = Math.Round(100.0 * (totalActiveOutgoingByExtension), ParserHelper.BuffDigit);
                }
            }
            else if (buff.Type == BuffType.Intensity)
            {
                uptime.Incoming = Math.Round(totalIncoming, ParserHelper.BuffDigit);
                uptime.IncomingByExtension = Math.Round(totalIncomingByExtension, ParserHelper.BuffDigit);
                uptime.IncomingByUnknownExtension = Math.Round(totalIncomingByUnknownExtension, ParserHelper.BuffDigit);
                uptime.Outgoing = Math.Round(totalOutgoing, ParserHelper.BuffDigit);
                uptime.OutgoingByExtension = Math.Round((totalOutgoingByExtension), ParserHelper.BuffDigit);
                //
                if (doActive &&playerActiveDuration > 0)
                {
                    uptimeActive.Incoming = Math.Round(totalActiveIncoming, ParserHelper.BuffDigit);
                    uptimeActive.IncomingByExtension = Math.Round(totalActiveIncomingByExtension, ParserHelper.BuffDigit);
                    uptimeActive.IncomingByUnknownExtension = Math.Round(totalActiveIncomingByUnknownExtension, ParserHelper.BuffDigit);
                    uptimeActive.Outgoing = Math.Round(totalActiveOutgoing, ParserHelper.BuffDigit);
                    uptimeActive.OutgoingByExtension = Math.Round((totalActiveOutgoingByExtension), ParserHelper.BuffDigit);
                }
            }
        }
        return (buffs, playerActiveDuration == phaseDuration ? buffs : activeBuffs);
    }

}
