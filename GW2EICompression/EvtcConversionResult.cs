namespace GW2EIEvtcConversion;

public readonly record struct EvtcConversionResult(
    string InputPath,
    string OutputPath,
    long InputSizeBytes,
    long OutputSizeBytes);
