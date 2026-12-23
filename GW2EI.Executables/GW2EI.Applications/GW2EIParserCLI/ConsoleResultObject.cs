
using System.Text.Json;
using System.Text.Json.Serialization;
using GW2EIParserCommons;

namespace GW2EIParserWinForms;

internal class ConsoleResultObject
{
    public static readonly JsonSerializerOptions Serializer = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly OperationController Controller;
    public string FileName => Controller.EvtcFile.Path;

    public bool Parsed => Controller.Parsed;
    public string Reason => Controller.Reason.ToString();
    public string Status => Controller.Status;
    public IReadOnlyList<string> GeneratedFiles => Controller.GeneratedFiles;
    public bool DPSReportUploadTentative => Controller.DPSReportUploadTentative;
    public bool DPSReportUploadFailed => Controller.DPSReportUploadFailed;
    public string DPSReportLink => Controller.DPSReportLink;
    public bool WingmanUploadTentative => Controller.WingmanUploadTentative;
    public bool WingmanUploadFailed => Controller.WingmanUploadFailed;
    public bool WingmanUploadRefused => Controller.WingmanUploadRefused;

    public long Elapsed => Controller.Elapsed;

    public ConsoleResultObject(OperationController controller)
    {
        Controller = controller;
    }
}
