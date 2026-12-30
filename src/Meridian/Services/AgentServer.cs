using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Meridian.Services;

/// <summary>Meridian as an MCP server for one agent on this computer: <c>Meridian.exe --mcp</c>, a JSON-RPC message on
/// each line in and out. It speaks the revision without a handshake and the ones with it.</summary>
public static class AgentServer
{
    private const string Newest = "2026-07-28", Handshake = "2025-11-25";
    private const string VersionKey = "io.modelcontextprotocol/protocolVersion", ServerKey = "io.modelcontextprotocol/serverInfo";
    private const int LongestLine = 1_000_000;

    private const string Instructions =
        "Meridian is the desktop shell of this Windows computer. With these tools you make and change its themes, and the widgets on its desktop, for the person you work for. "
        + "Call meridian_guide for the kind you are asked for before you write one. Look at the picture that comes back and put right what is wrong with it. "
        + "Use real data sources for widgets and never made-up figures.";

    private static readonly string[] s_handshakes = [Handshake, "2025-06-18", "2025-03-26", "2024-11-05"];

    public static void Run()
    {
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        using Stream output = Console.OpenStandardOutput();
        while (input.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (Answer(line) is { } answer)
            {
                output.Write(Encoding.UTF8.GetBytes(answer.ToJsonString() + "\n"));
                output.Flush();
            }
        }
    }

    /// <summary>The answer to one message; null for one that wants none.</summary>
    private static JsonObject? Answer(string line)
    {
        JsonObject? asked;
        try
        {
            asked = line.Length > LongestLine ? null : JsonNode.Parse(line) as JsonObject;
        }
        catch (JsonException)
        {
            return Refused(null, -32700, "This isn't JSON.");
        }

        if (asked == null || Text(asked["method"]) is not { } method)
        {
            // An answer to something never asked has an id and no method.
            return asked != null && (asked.ContainsKey("result") || asked.ContainsKey("error")) ? null : Refused(asked?["id"], -32600, "This isn't a request.");
        }

        if (!asked.ContainsKey("id"))
        {
            return null;
        }

        JsonNode? id = asked["id"];
        try
        {
            var with = asked["params"] as JsonObject;
            string? version = Text((with?["_meta"] as JsonObject)?[VersionKey]);
            if (version != null && version != Newest)
            {
                return Refused(id, -32022, "Unsupported protocol version", new JsonObject { ["supported"] = new JsonArray(Newest, Handshake), ["requested"] = version });
            }

            bool isNew = version != null;
            JsonObject? result = method switch
            {
                "server/discover" => new JsonObject
                {
                    ["supportedVersions"] = new JsonArray(Newest, Handshake),
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["_meta"] = new JsonObject { [ServerKey] = Self() },
                    ["instructions"] = Instructions,
                    ["ttlMs"] = 3_600_000,
                    ["cacheScope"] = "public",
                },
                "initialize" => new JsonObject
                {
                    ["protocolVersion"] = Text(with?["protocolVersion"]) is { } wanted && s_handshakes.Contains(wanted) ? wanted : Handshake,
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = Self(),
                    ["instructions"] = Instructions,
                },
                "ping" => [],
                "tools/list" => new JsonObject { ["tools"] = AgentTools.List() },
                "tools/call" => AgentTools.Call(Text(with?["name"]) ?? "", with?["arguments"] as JsonObject ?? []),
                _ => null,
            };
            if (result == null)
            {
                return method == "tools/call" ? Refused(id, -32602, "Unknown tool: " + Text(with?["name"])) : Refused(id, -32601, "Method not found: " + method);
            }

            if (isNew || method == "server/discover")
            {
                result["resultType"] = "complete";
                if (method == "tools/list")
                {
                    result["ttlMs"] = 3_600_000;
                    result["cacheScope"] = "public";
                }
            }

            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["result"] = result };
        }
        catch (Exception error)
        {
            Log.Write("Agent " + method, error);
            return Refused(id, -32603, "Meridian couldn't do that: " + error.Message);
        }
    }

    public static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private static JsonObject Self() => new() { ["name"] = "meridian", ["title"] = "Meridian", ["version"] = "1.1.0" };

    private static JsonObject Refused(JsonNode? id, int code, string message, JsonObject? data = null)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message };
        if (data != null)
        {
            error["data"] = data;
        }

        return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["error"] = error };
    }
}
