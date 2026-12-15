using GW2EIEvtcParser.EIData;
using GW2EIEvtcParser.ParsedData;

namespace GW2EIEvtcParser;

public class CachingCollectionWithTarget<T> : CachingCollectionCustom<SingleActor, T>
{

    private static readonly SingleActor _nullActor = new DummyActor(ParserHelper._nullAgent);

    public CachingCollectionWithTarget(int theoriticalMaxCount, ParsedEvtcLog log) : base(log, _nullActor, theoriticalMaxCount / 10 + 1)
    {
    }
}


public class CachingCollectionWithAgentTarget<T> : CachingCollectionCustom<AgentItem, T>
{
    public CachingCollectionWithAgentTarget(int theoriticalMaxCount, ParsedEvtcLog log) : base(log, ParserHelper._nullAgent, theoriticalMaxCount / 10 + 1)
    {
    }
}
