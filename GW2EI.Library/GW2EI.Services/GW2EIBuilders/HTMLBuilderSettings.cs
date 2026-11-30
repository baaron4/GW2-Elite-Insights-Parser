namespace GW2EIBuilders;

public class HTMLBuilderSettings
{

    public bool HTMLLightTheme { get; init; } = false;

    public bool ExternalHTMLScripts { get; init; } = false;

    public readonly string? ExternalHtmlScriptsPath;

    public readonly string? ExternalHtmlScriptsCdn;
    public bool CompressJson { get; init; } = true;

    public HTMLBuilderSettings()
    {
    }

    public HTMLBuilderSettings(string? externalHTMLScriptsPath, string? externalHTMLScriptsCdn)
    {
        ExternalHtmlScriptsPath = externalHTMLScriptsPath;
        ExternalHtmlScriptsCdn = externalHTMLScriptsCdn;
    }
}
