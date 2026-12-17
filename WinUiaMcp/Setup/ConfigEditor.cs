using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WinUiaMcp.Setup;

internal enum Registration { NoFile, NoEntry, Registered, Unreadable }

internal enum Outcome { Added, Updated, Unchanged, Removed, NotPresent, Refused }

/// <summary>What a read of a client's config found. <see cref="Command"/> is the registered path when there is one.</summary>
internal sealed record Status(Registration Registration, string? Command, string? Detail = null);

internal sealed record EditResult(Outcome Outcome, string Message)
{
    /// <summary>A refusal leaves the file untouched and makes the command exit non-zero.</summary>
    public bool Failed => Outcome == Outcome.Refused;
}

/// <summary>
/// Reads and edits one MCP client's JSON config file, and nothing else: no process is started, and every
/// key and value other than the win-uia entry is kept as it is. A file with comments (JSONC) is never rewritten.
/// </summary>
internal static class ConfigEditor
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Status Read(McpClient client)
    {
        if (!File.Exists(client.ConfigPath)) return new(Registration.NoFile, null);
        var load = Load(File.ReadAllText(client.ConfigPath));
        if (load.Error is not null) return new(Registration.Unreadable, null, load.Error);
        var servers = load.Root![client.ServersKey];
        if (servers is null) return new(Registration.NoEntry, null);
        if (servers is not JsonObject so) return new(Registration.Unreadable, null, $"\"{client.ServersKey}\" is not an object");
        if (!so.TryGetPropertyValue(McpClient.ServerName, out var entry) || entry is null) return new(Registration.NoEntry, null);
        var command = (entry as JsonObject)?["command"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        return new(Registration.Registered, command);
    }

    /// <summary>Test hook: runs after a file was read and changed in memory, right before the write check.</summary>
    [ThreadStatic] internal static Action<string>? BeforeWriteForTests;

    public static EditResult Add(McpClient client, string exePath) => Modify(client, exePath, root =>
    {
        var serversNode = root[client.ServersKey];
        if (serversNode is not null && serversNode is not JsonObject) return Refuse(client, exePath, $"\"{client.ServersKey}\" is not an object");
        var servers = serversNode as JsonObject;
        if (servers is null) { servers = new JsonObject(); root[client.ServersKey] = servers; }

        var existed = servers.TryGetPropertyValue(McpClient.ServerName, out var old) && old is not null;
        if (existed && old is not JsonObject) return Refuse(client, exePath, $"the existing \"{McpClient.ServerName}\" entry is not an object");
        var entry = (old as JsonObject) ?? new JsonObject();

        if (existed && (entry["command"] as JsonValue)?.TryGetValue<string>(out var current) == true
            && string.Equals(current, exePath, StringComparison.OrdinalIgnoreCase)
            && (!client.IncludeType || (entry["type"] as JsonValue)?.TryGetValue<string>(out var t) == true && t == "stdio"))
            return new(Outcome.Unchanged, $"already registered with {exePath}");

        // Keep any other keys of an existing entry (env, ...); set the ones this tool owns.
        if (client.IncludeType) entry["type"] = "stdio";
        entry["command"] = exePath;
        entry["args"] = new JsonArray();
        servers[McpClient.ServerName] = entry;
        return existed ? new(Outcome.Updated, $"updated to {exePath}") : new(Outcome.Added, $"added with {exePath}");
    });

    public static EditResult Remove(McpClient client)
    {
        if (!File.Exists(client.ConfigPath)) return new(Outcome.NotPresent, "no config file");
        return Modify(client, null, root =>
        {
            if (root[client.ServersKey] is not JsonObject servers || !servers.ContainsKey(McpClient.ServerName))
                return new(Outcome.NotPresent, "not registered");
            servers.Remove(McpClient.ServerName);
            return new(Outcome.Removed, "removed");
        });
    }

    /// <summary>
    /// Read, change and replace in one go. A client such as Claude Code writes its own file while it runs, so the
    /// window between reading and writing is kept as short as it can be: the change is made in memory, then the
    /// file's last-write time and length are compared with the ones read, and if they differ the whole thing is
    /// done once more from a fresh read. A second change in between is reported, not overwritten.
    /// </summary>
    private static EditResult Modify(McpClient client, string? exePath, Func<JsonObject, EditResult> change)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var stamp = Stamp(client.ConfigPath);
            var text = File.Exists(client.ConfigPath) ? File.ReadAllText(client.ConfigPath) : "";
            var load = Load(text);
            if (load.Error is not null)
                return exePath is not null ? Refuse(client, exePath, load.Error)
                    : new(Outcome.Refused, $"{load.Error}; the file was not changed. Remove the \"{McpClient.ServerName}\" entry under \"{client.ServersKey}\" by hand in {client.ConfigPath}");
            var root = load.Root!;
            var result = change(root);
            if (result.Outcome is not (Outcome.Added or Outcome.Updated or Outcome.Removed)) return result;

            BeforeWriteForTests?.Invoke(client.ConfigPath);
            if (Stamp(client.ConfigPath) != stamp) continue;       // the file changed under us: read it again
            Write(client.ConfigPath, root);
            return result;
        }
        return new(Outcome.Refused, $"{client.ConfigPath} kept changing while it was edited (is {client.Name} running?); nothing was written. Close {client.Name} and try again.");
    }

    private static (DateTime LastWriteUtc, long Length) Stamp(string path)
        => File.Exists(path) ? (File.GetLastWriteTimeUtc(path), new FileInfo(path).Length) : (DateTime.MinValue, -1);

    /// <summary>The entry as it would be written, for printing when a file cannot be edited.</summary>
    public static string EntryText(McpClient client, string exePath)
    {
        var entry = new JsonObject();
        if (client.IncludeType) entry["type"] = "stdio";
        entry["command"] = exePath;
        entry["args"] = new JsonArray();
        var wrapper = new JsonObject { [client.ServersKey] = new JsonObject { [McpClient.ServerName] = entry } };
        return wrapper.ToJsonString(WriteOptions);
    }

    private static EditResult Refuse(McpClient client, string exePath, string why) =>
        new(Outcome.Refused,
            $"{why}; the file was not changed. Add this by hand to {client.ConfigPath} (merge it into the existing \"{client.ServersKey}\"):{Environment.NewLine}{EntryText(client, exePath)}");

    private static (JsonObject? Root, string? Error) Load(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (new JsonObject(), null);
        try
        {
            return JsonNode.Parse(text) is JsonObject o ? (o, null) : (null, "the file's top level is not a JSON object");
        }
        catch (JsonException)
        {
            // Strict parsing failed. Tell comments and trailing commas (JSONC) from plain broken JSON.
            try
            {
                JsonNode.Parse(text, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                return (null, "the file has comments or trailing commas (JSONC), which would be lost on a rewrite");
            }
            catch (JsonException)
            {
                return (null, "the file is not valid JSON");
            }
        }
    }

    /// <summary>Writes indented UTF-8 without a BOM, after a one-time backup, through a temp file in the same folder.</summary>
    private static void Write(string path, JsonObject root)
    {
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        if (File.Exists(path))
        {
            var backup = path + ".winuia.bak";
            if (!File.Exists(backup)) File.Copy(path, backup);
        }
        var temp = Path.Combine(dir, Path.GetFileName(path) + ".winuia.tmp");
        File.WriteAllText(temp, root.ToJsonString(WriteOptions) + Environment.NewLine, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}
