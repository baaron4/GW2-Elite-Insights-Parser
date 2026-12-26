namespace GW2EIEvtcConversion;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        return await EvtcConversion.ProcessArgs(args);
    }
}
