namespace UnityWebGlTestServer.Configuration;

public sealed class WebGlServerOptions
{
    public const string SectionName = "WebGlServer";

    public string BuildPath { get; set; } = "WebGlBuild";

    public string DefaultFileName { get; set; } = "index.html";

    public int Port { get; set; } = 8080;
}
