using static GW2EIEvtcParser.ParserHelpers.SupportedFileFormats;

namespace GW2EIEvtcParser.ParserHelpers;

public class EvtcFile
{
    public readonly string Format;
    public readonly FileInfo FileInfo;
    public readonly string BaseName;
    public bool IsCompressed => Format == ZEvtc || Format == EvtcZip || Format == EvtcBr;
    public bool IsValidFormat => Format.Length > 0;
    public string Path => FileInfo.FullName;
    public string Name => FileInfo.Name;
    public EvtcFile(string path) : this (new FileInfo(path))
    {
    }
    public EvtcFile(FileInfo fInfo)
    {
        FileInfo = fInfo;
        string? format = Path switch
        {
            string file when file.EndsWith(ZEvtc, StringComparison.OrdinalIgnoreCase) => ZEvtc,
            string file when file.EndsWith(EvtcZip, StringComparison.OrdinalIgnoreCase) => EvtcZip,
            string file when file.EndsWith(EvtcBr, StringComparison.OrdinalIgnoreCase) => EvtcBr,
            string file when file.EndsWith(Evtc, StringComparison.OrdinalIgnoreCase) => Evtc,
            _ => "",
        };
        Format = format;
        BaseName = FileInfo.Name[..^format.Length];

    }
}
