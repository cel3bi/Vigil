using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vigil.Core;

internal static class DiscordBot
{
    internal const string Portal = "https://discord.com/developers/applications";

    internal static string Api { get; set; } = (TestMode.On ? Paths.Env("VIGIL_TEST_DISCORD") : null) ?? "https://discord.com/api/v10";

    internal static string Gateway { get; set; } = (TestMode.On ? Paths.Env("VIGIL_TEST_DISCORD_GATEWAY") : null) ?? "wss://gateway.discord.gg/?v=10&encoding=json";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    internal static async Task<(string? App, string? Problem)> SetUpAsync(string token)
    {
        token = token.Trim();
        if (TestMode.On && Paths.Env("VIGIL_TEST_DISCORD") is null) return (null, "Not in a test.");
        if (token.Length < 50 || token.Any(char.IsWhiteSpace)) return (null, "That isn't a bot token. In Bot, click Reset Token, then Copy.");
        try
        {
            using var me = await Send(HttpMethod.Get, "/applications/@me", token, null).ConfigureAwait(false);
            if (me.StatusCode is System.Net.HttpStatusCode.Unauthorized) return (null, "Discord didn't take that token. Reset it and copy it again.");
            if (!me.IsSuccessStatusCode) return (null, $"Discord said no ({(int)me.StatusCode}). Try again in a minute.");
            string? app = JsonNode.Parse(await me.Content.ReadAsStringAsync().ConfigureAwait(false))?["id"]?.GetValue<string>();
            if (app is null) return (null, "Discord's answer made no sense. Try again in a minute.");
            var commands = new JsonArray(Command("lock", "Lock the PC with Vigil"), Command("status", "Is the PC locked?"));
            using var put = await Send(HttpMethod.Put, $"/applications/{app}/commands", token, commands).ConfigureAwait(false);
            if (!put.IsSuccessStatusCode) return (null, $"Discord didn't take the commands ({(int)put.StatusCode}). Try again in a minute.");
            Log.Write("Discord: /lock and /status are set up.");
            return (app, null);
        }
        catch (Exception ex)
        {
            Log.Write("Discord: " + ex.GetType().Name);
            return (null, "Couldn't reach Discord. Check your connection.");
        }
    }

    private static JsonObject Command(string name, string description) => new()
    {
        ["name"] = name,
        ["type"] = 1,
        ["description"] = description,
        ["default_member_permissions"] = "0",
        ["contexts"] = new JsonArray(0),
        ["integration_types"] = new JsonArray(0),
    };

    internal static string InviteLink(string app) => $"https://discord.com/oauth2/authorize?client_id={app}&scope=bot%20applications.commands&permissions=0";

    private static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, JsonNode? body, CancellationToken stop = default)
    {
        var request = new HttpRequestMessage(method, Api + path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
        request.Headers.UserAgent.ParseAdd("DiscordBot (https://github.com/celubos/Vigil, 1.0)");
        if (body is not null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return Http.SendAsync(request, stop);
    }

    internal static async Task ListenAsync(string token, Func<string, string> locking, Func<string> status, CancellationToken stop)
    {
        int wait = 2;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (await SessionAsync(token, locking, status, stop).ConfigureAwait(false)) wait = 2;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Refused ex)
            {
                Log.Write($"Discord: {ex.Message} Not listening for /lock any more.");
                return;
            }
            catch (Exception ex) { Log.Write("Discord: " + ex.GetType().Name + "; trying again."); }
            try { await Task.Delay(TimeSpan.FromSeconds(wait), stop).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            wait = Math.Min(wait * 2, 300);
        }
    }

    private sealed class Refused(string why) : Exception(why);

    private static async Task<HashSet<string>> MakersAsync(string token, CancellationToken stop)
    {
        using var me = await Send(HttpMethod.Get, "/applications/@me", token, null, stop).ConfigureAwait(false);
        if (me.StatusCode is System.Net.HttpStatusCode.Unauthorized) throw new Refused("Discord didn't take the bot's token.");
        me.EnsureSuccessStatusCode();
        var app = JsonNode.Parse(await me.Content.ReadAsStringAsync(stop).ConfigureAwait(false));
        var makers = new HashSet<string>();
        if (app?["team"]?["members"] is JsonArray team)
        {
            foreach (var member in team)
                if ((string?)member?["user"]?["id"] is { } id) makers.Add(id);
        }
        else if ((string?)app?["owner"]?["id"] is { } owner) makers.Add(owner);
        return makers.Count > 0 ? makers : throw new IOException("no owner");
    }

    private static async Task<string?> GuildOwnerAsync(string guild, string token)
    {
        if (guild.Length == 0 || !guild.All(char.IsAsciiDigit)) return null;
        try
        {
            using var r = await Send(HttpMethod.Get, $"/guilds/{guild}", token, null).ConfigureAwait(false);
            if (!r.IsSuccessStatusCode) return null;
            return (string?)JsonNode.Parse(await r.Content.ReadAsStringAsync().ConfigureAwait(false))?["owner_id"];
        }
        catch (Exception ex)
        {
            Log.Write("Discord: couldn't look up a server: " + ex.GetType().Name);
            return null;
        }
    }

    private static async Task<bool> SessionAsync(string token, Func<string, string> locking, Func<string> status, CancellationToken stop)
    {
        var makers = await MakersAsync(token, stop).ConfigureAwait(false);
        var owners = new Dictionary<string, string>();
        using var ws = new ClientWebSocket();
        using var sending = new SemaphoreSlim(1);
        using var over = CancellationTokenSource.CreateLinkedTokenSource(stop);
        await ws.ConnectAsync(new Uri(Gateway), stop).ConfigureAwait(false);
        long? seq = null;
        bool ready = false;

        async Task Say(object message)
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(message);
            await sending.WaitAsync(over.Token).ConfigureAwait(false);
            try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, over.Token).ConfigureAwait(false); }
            finally { sending.Release(); }
        }

        using var hello = await ReceiveAsync(ws, stop).ConfigureAwait(false) ?? throw new IOException("closed at once");
        if (hello.RootElement.GetProperty("op").GetInt32() != 10) throw new IOException("no hello");
        int every = hello.RootElement.GetProperty("d").GetProperty("heartbeat_interval").GetInt32();
        var heart = Task.Run(async () =>
        {
            await Task.Delay(Random.Shared.Next(every), over.Token).ConfigureAwait(false);
            while (!over.IsCancellationRequested)
            {
                await Say(new { op = 1, d = seq }).ConfigureAwait(false);
                await Task.Delay(every, over.Token).ConfigureAwait(false);
            }
        }, over.Token);
        try
        {
            await Say(new { op = 2, d = new { token, intents = 0, properties = new { os = "windows", browser = "Vigil", device = "Vigil" } } }).ConfigureAwait(false);
            while (true)
            {
                using var message = await ReceiveAsync(ws, stop).ConfigureAwait(false);
                if (message is null)
                {
                    int code = (int?)ws.CloseStatus ?? 0;
                    if (code == 4004) throw new Refused("Discord didn't take the bot's token.");
                    if (code is >= 4010 and <= 4014) throw new Refused($"Discord wouldn't connect the bot ({code}).");
                    return ready;
                }
                var m = message.RootElement;
                if (m.TryGetProperty("s", out var s) && s.ValueKind == JsonValueKind.Number) seq = s.GetInt64();
                switch (m.GetProperty("op").GetInt32())
                {
                    case 0 when m.GetProperty("t").GetString() == "READY":
                        ready = true;
                        Log.Write("Discord: listening for /lock and /status.");
                        break;
                    case 0 when m.GetProperty("t").GetString() == "INTERACTION_CREATE":
                        await AnswerAsync(m.GetProperty("d"), token, makers, owners, locking, status).ConfigureAwait(false);
                        break;
                    case 1:
                        await Say(new { op = 1, d = seq }).ConfigureAwait(false);
                        break;
                    case 7 or 9:
                        return ready;
                }
            }
        }
        finally
        {
            over.Cancel();
            try { await heart.ConfigureAwait(false); } catch { }
            if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived)
                try { await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); } catch { }
        }
    }

    private static async Task AnswerAsync(JsonElement d, string token, HashSet<string> makers, Dictionary<string, string> owners, Func<string, string> locking, Func<string> status)
    {
        if (d.GetProperty("type").GetInt32() != 2) return;
        string id = d.GetProperty("id").GetString()!, reply = d.GetProperty("token").GetString()!;
        string name = d.TryGetProperty("data", out var data) && data.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        var member = d.TryGetProperty("member", out var mm) ? mm : default;
        string who = member.ValueKind == JsonValueKind.Object && member.TryGetProperty("user", out var u) && u.TryGetProperty("username", out var un) ? un.GetString() ?? "someone" : "someone";
        bool admin = member.ValueKind == JsonValueKind.Object && member.TryGetProperty("permissions", out var p) && ulong.TryParse(p.GetString(), out ulong bits) && (bits & 0x8) != 0;
        string guild = d.TryGetProperty("guild_id", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString()! : "";
        string answer;
        if (name is not ("lock" or "status")) answer = "Vigil only knows /lock and /status.";
        else if (!await TheirsAsync()) answer = "This bot only works in its owner's servers.";
        else if (!admin) answer = "Only this server's admins can use Vigil.";
        else answer = name == "lock" ? locking(who) : status();
        try
        {
            var body = new JsonObject { ["type"] = 4, ["data"] = new JsonObject { ["content"] = answer, ["flags"] = 64 } };
            using var r = await Send(HttpMethod.Post, $"/interactions/{id}/{reply}/callback", null, body).ConfigureAwait(false);
            if (!r.IsSuccessStatusCode) Log.Write($"Discord: answer not taken ({(int)r.StatusCode}).");
        }
        catch (Exception ex) { Log.Write("Discord: answer not sent: " + ex.GetType().Name); }

        async Task<bool> TheirsAsync()
        {
            if (!owners.TryGetValue(guild, out var owner) && await GuildOwnerAsync(guild, token).ConfigureAwait(false) is { } found)
                owners[guild] = owner = found;
            return owner is not null && makers.Contains(owner);
        }
    }

    private static async Task<JsonDocument?> ReceiveAsync(ClientWebSocket ws, CancellationToken stop)
    {
        var buffer = new byte[16 * 1024];
        using var all = new MemoryStream();
        while (true)
        {
            var r = await ws.ReceiveAsync(buffer, stop).ConfigureAwait(false);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            all.Write(buffer, 0, r.Count);
            if (all.Length > 8 * 1024 * 1024) throw new IOException("too big");
            if (r.EndOfMessage) break;
        }
        return JsonDocument.Parse(all.ToArray());
    }
}
