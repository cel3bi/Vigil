using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using Vigil.Core;
using Xunit;

namespace Vigil.Tests;

internal sealed class FakeDiscord : IDisposable
{
    private readonly HttpListener http = new();
    private readonly CancellationTokenSource stop = new();
    internal readonly int Port;
    internal readonly BlockingCollection<(string Method, string Path, string Auth, string Body)> Requests = [];
    internal readonly BlockingCollection<JsonNode> FromBot = [];
    private WebSocket? socket;
    internal string Token = "MTIzNDU2Nzg5MDEyMzQ1Njc4.GAbCdE.fake-token-that-is-long-enough-for-vigil";

    internal FakeDiscord()
    {
        var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        Port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        http.Prefixes.Add($"http://localhost:{Port}/");
        http.Start();
        _ = Task.Run(Serve);
    }

    internal string Api => $"http://localhost:{Port}/api";
    internal string Gateway => $"ws://localhost:{Port}/gateway";

    private async Task Serve()
    {
        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext c;
            try { c = await http.GetContextAsync(); } catch { return; }
            _ = Task.Run(() => Handle(c));
        }
    }

    private async Task Handle(HttpListenerContext c)
    {
        string path = c.Request.Url!.AbsolutePath;
        if (path == "/gateway" && c.Request.IsWebSocketRequest)
        {
            var ws = (await c.AcceptWebSocketAsync(null)).WebSocket;
            socket = ws;
            await Send(new JsonObject { ["op"] = 10, ["d"] = new JsonObject { ["heartbeat_interval"] = 41250 } });
            var buffer = new byte[65536];
            while (ws.State == WebSocketState.Open)
            {
                WebSocketReceiveResult r;
                try { r = await ws.ReceiveAsync(buffer, stop.Token); } catch { return; }
                if (r.MessageType == WebSocketMessageType.Close)
                {
                    try { await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
                    return;
                }
                FromBot.Add(JsonNode.Parse(Encoding.UTF8.GetString(buffer, 0, r.Count))!);
            }
            return;
        }
        string body = await new StreamReader(c.Request.InputStream).ReadToEndAsync();
        string auth = c.Request.Headers["Authorization"] ?? "";
        Requests.Add((c.Request.HttpMethod, path, auth, body));
        (int status, string answer) = (c.Request.HttpMethod, path) switch
        {
            _ when auth != "Bot " + Token && !path.StartsWith("/api/interactions/") => (401, """{"message":"401: Unauthorized"}"""),
            ("GET", "/api/applications/@me") => (200, """{"id":"424242","name":"Vigil","owner":{"id":"7"}}"""),
            ("GET", "/api/guilds/100") => (200, """{"id":"100","owner_id":"7"}"""),
            ("GET", "/api/guilds/200") => (200, """{"id":"200","owner_id":"8"}"""),
            ("PUT", "/api/applications/424242/commands") => (200, "[]"),
            ("POST", _) when path.StartsWith("/api/interactions/") => (204, ""),
            _ => (404, "{}"),
        };
        c.Response.StatusCode = status;
        byte[] bytes = Encoding.UTF8.GetBytes(answer);
        await c.Response.OutputStream.WriteAsync(bytes);
        c.Response.Close();
    }

    internal Task Send(JsonNode message) =>
        socket!.SendAsync(Encoding.UTF8.GetBytes(message.ToJsonString()), WebSocketMessageType.Text, true, CancellationToken.None);

    internal Task Close(int code) => socket!.CloseOutputAsync((WebSocketCloseStatus)code, "", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

    internal bool Connected => socket is { State: WebSocketState.Open };

    internal Task Command(string name, bool admin, string id = "1", string user = "pat", string guild = "100") => Send(new JsonObject
    {
        ["op"] = 0, ["t"] = "INTERACTION_CREATE", ["s"] = 2,
        ["d"] = new JsonObject
        {
            ["id"] = id, ["token"] = "reply-" + id, ["type"] = 2, ["guild_id"] = guild, ["data"] = new JsonObject { ["name"] = name },
            ["member"] = new JsonObject { ["permissions"] = admin ? "2147483656" : "1024", ["user"] = new JsonObject { ["username"] = user } },
        },
    });

    public void Dispose()
    {
        stop.Cancel();
        try { http.Stop(); } catch { }
    }
}

public class DiscordTests : IDisposable
{
    private readonly FakeDiscord discord = new();

    public DiscordTests()
    {
        DiscordBot.Api = discord.Api;
        DiscordBot.Gateway = discord.Gateway;
    }

    public void Dispose() => discord.Dispose();

    private static T Next<T>(BlockingCollection<T> from, int seconds = 10)
    {
        Assert.True(from.TryTake(out var item, TimeSpan.FromSeconds(seconds)), "Nothing came.");
        return item!;
    }

    private JsonNode FromBot(int op, int seconds = 10)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            var left = until - DateTime.UtcNow;
            JsonNode? m = null;
            Assert.True(left > TimeSpan.Zero && discord.FromBot.TryTake(out m, left), $"No op {op} came.");
            if ((int)m!["op"]! == op) return m;
        }
    }

    private string Reply(string id)
    {
        var r = Next(discord.Requests);
        while (r.Method == "GET") r = Next(discord.Requests);
        Assert.Equal($"/api/interactions/{id}/reply-{id}/callback", r.Path);
        Assert.Equal("", r.Auth);
        var body = JsonNode.Parse(r.Body)!;
        Assert.Equal(4, (int)body["type"]!);
        Assert.Equal(64, (int)body["data"]!["flags"]!);
        return (string)body["data"]!["content"]!;
    }

    [Fact]
    public async Task Setting_it_up_checks_the_token_and_gives_the_bot_only_lock()
    {
        Environment.SetEnvironmentVariable("VIGIL_TEST_DISCORD", discord.Api);
        try
        {
            Assert.NotNull((await DiscordBot.SetUpAsync("too short")).Problem);
            Assert.Contains("didn't take", (await DiscordBot.SetUpAsync(discord.Token.Replace("fake", "fale"))).Problem);
            var (app, problem) = await DiscordBot.SetUpAsync(" " + discord.Token + "\n");
            Assert.Null(problem);
            Assert.Equal("424242", app);
            var put = discord.Requests.Last();
            Assert.Equal(("PUT", "/api/applications/424242/commands", "Bot " + discord.Token), (put.Method, put.Path, put.Auth));
            var commands = JsonNode.Parse(put.Body)!.AsArray();
            Assert.Equal(["lock", "status"], commands.Select(c => (string?)c!["name"]));
            Assert.All(commands, c =>
            {
                Assert.Equal("0", (string?)c!["default_member_permissions"]);
                Assert.Equal("[0]", c["contexts"]!.ToJsonString());
            Assert.Equal("[0]", c["integration_types"]!.ToJsonString());
            });
            Assert.Contains("client_id=424242", DiscordBot.InviteLink("424242"));
        }
        finally { Environment.SetEnvironmentVariable("VIGIL_TEST_DISCORD", null); }
    }

    [Fact]
    public async Task Only_an_admin_in_the_owners_server_can_lock_or_ask_and_nothing_else_can_be_asked()
    {
        var locks = new ConcurrentQueue<string>();
        int asked = 0;
        using var stop = new CancellationTokenSource();
        var listening = DiscordBot.ListenAsync(discord.Token, who => { locks.Enqueue(who); return "Locking it now."; }, () => { asked++; return "Not locked."; }, stop.Token);

        var identify = FromBot(2);
        Assert.Equal(2, (int)identify["op"]!);
        Assert.Equal(discord.Token, (string?)identify["d"]!["token"]);
        Assert.Equal(0, (int)identify["d"]!["intents"]!);
        await discord.Send(JsonNode.Parse("""{"op":0,"t":"READY","s":1,"d":{"user":{"username":"Vigil"}}}""")!);

        await discord.Command("lock", admin: false, id: "1");
        Assert.Equal("Only this server's admins can use Vigil.", Reply("1"));
        await discord.Command("status", admin: false, id: "2");
        Assert.Equal("Only this server's admins can use Vigil.", Reply("2"));
        Assert.Empty(locks);
        Assert.Equal(0, asked);

        await discord.Command("unlock", admin: true, id: "3");
        Assert.Equal("Vigil only knows /lock and /status.", Reply("3"));
        Assert.Empty(locks);

        await discord.Command("lock", admin: true, id: "6", guild: "200");
        Assert.Equal("This bot only works in its owner's servers.", Reply("6"));
        await discord.Command("status", admin: true, id: "7", guild: "300");
        Assert.Equal("This bot only works in its owner's servers.", Reply("7"));
        Assert.Empty(locks);
        Assert.Equal(0, asked);

        await discord.Command("status", admin: true, id: "4");
        Assert.Equal("Not locked.", Reply("4"));
        Assert.Equal(1, asked);
        Assert.Empty(locks);

        await discord.Command("lock", admin: true, id: "5", user: "owner");
        Assert.Equal("Locking it now.", Reply("5"));
        Assert.Equal(["owner"], locks);

        await discord.Send(JsonNode.Parse("""{"op":1,"d":null}""")!);
        FromBot(1);

        stop.Cancel();
        await listening.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task A_token_Discord_turns_down_ends_it_and_a_dropped_connection_does_not()
    {
        using var stop = new CancellationTokenSource();
        var listening = DiscordBot.ListenAsync(discord.Token, _ => "", () => "", stop.Token);
        try
        {
            FromBot(2);
            await discord.Close(1001);
            FromBot(2, 15);
            await discord.Close(4004);
            await listening.WaitAsync(TimeSpan.FromSeconds(10));
            await DiscordBot.ListenAsync(discord.Token.Replace("fake", "fale"), _ => "", () => "", stop.Token).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally { stop.Cancel(); }
    }
}
