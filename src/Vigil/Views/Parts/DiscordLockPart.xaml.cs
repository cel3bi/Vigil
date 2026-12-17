using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Vigil.Core;

namespace Vigil.Views;

public partial class DiscordLockPart : SettingsPage
{
    public DiscordLockPart()
    {
        InitializeComponent();
        OpenPortal.Click += (_, _) => Browse(DiscordBot.Portal);
        Connect.Click += async (_, _) => await ConnectAsync();
        Token.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ConnectAsync(); };
        Invite.Click += (_, _) => { if (Config.BotApp is { } app) Browse(DiscordBot.InviteLink(app)); };
        RemoveBot.Click += (_, _) =>
        {
            if (!Change(c => ConfigStore.WriteBotToken(c, null, null))) return;
            Session.Announce(Tray.Apply(Config));
            BotNote.Say("Discord can't lock this PC any more. Delete the bot in the Developer Portal if you like.");
            Load();
        };
    }

    private protected override void Fill()
    {
        bool on = Config.BotProtected is not null;
        SetUp.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        Done.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task ConnectAsync()
    {
        string token = Token.Password.Trim();
        if (token.Length == 0) { Token.Focus(); return; }
        Connect.IsEnabled = false;
        Connect.Content = "Checking";
        BotNote.Say("Checking with Discord.");
        var (app, problem) = await DiscordBot.SetUpAsync(token);
        Connect.Content = "Connect";
        Connect.IsEnabled = true;
        if (problem is not null) { BotNote.Say(problem, NoteKind.Bad); return; }
        Token.Clear();
        if (!Change(c => ConfigStore.WriteBotToken(c, token, app))) return;
        Session.Announce(Tray.Apply(Config));
        BotNote.Say("Connected. Now add it to your server.", NoteKind.Good);
        Load();
        Browse(DiscordBot.InviteLink(app!));
    }

    private static void Browse(string link)
    {
        if (TestMode.On) { Log.Write("TEST: not opened."); return; }
        try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Log.Write("Couldn't open the browser: " + ex.GetType().Name); }
    }
}
