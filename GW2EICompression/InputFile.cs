using static GW2EIEvtcParser.ParserHelpers.SupportedFileFormats;

namespace GW2EIEvtcConversion;

public sealed record InputFile(string Path, string Format, string BaseName)
{
    public static InputFile? FromPath(string path)
    {
        string? format = path switch
        {
            string file when file.EndsWith(ZEvtc, StringComparison.OrdinalIgnoreCase) => ZEvtc,
            string file when file.EndsWith(EvtcZip, StringComparison.OrdinalIgnoreCase) => EvtcZip,
            string file when file.EndsWith(EvtcBr, StringComparison.OrdinalIgnoreCase) => EvtcBr,
            string file when file.EndsWith(Evtc, StringComparison.OrdinalIgnoreCase) => Evtc,
            _ => null,
        };

        if (string.IsNullOrEmpty(format))
        {
            return null;
        }

        string fileName = System.IO.Path.GetFileName(path);
        string baseName = fileName[..^format.Length];

        return new InputFile(path, format, baseName);
    }
}
