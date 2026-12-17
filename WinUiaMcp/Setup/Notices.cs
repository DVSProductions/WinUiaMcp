using System.Reflection;

namespace WinUiaMcp.Setup;

/// <summary>The license and third-party notices embedded in the exe (MIT requires the notice in every copy).</summary>
internal static class Notices
{
    public static string Read(string resource)
    {
        using var s = typeof(Notices).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Resource {resource} is not embedded.");
        using var r = new StreamReader(s);
        return r.ReadToEnd().TrimEnd();
    }
}
