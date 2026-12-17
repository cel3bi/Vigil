using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Vigil.Core;

namespace Vigil.Views;

public partial class AlertsPage : SettingsPage
{
    private readonly DispatcherTimer typed = new() { Interval = TimeSpan.FromMilliseconds(700) };

    public AlertsPage()
    {
        InitializeComponent();
        Use(Details, FromDiscord);
        ShowHow.Click += (_, _) => Open("Get notified");
        Link.TextChanged += (_, _) => { if (!Filling) { Judge(left: false); typed.Stop(); typed.Start(); } };
        Link.LostKeyboardFocus += (_, _) => { if (Link.IsReadOnly) return; Judge(left: true); SaveLink(); ShowLink(); };
        Link.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { SaveLink(); ShowLink(); } };
        typed.Tick += (_, _) => SaveLink();
        RemoveLink.Click += (_, _) => { if (Change(c => ConfigStore.WriteAlertUrl(c, null))) { Load(); Link.Focus(); } };
        Test.Click += async (_, _) => await TestAsync();
    }

    internal override SettingsGroup? Group => SettingsGroup.Alarm;
    internal override string ResetWords => "Reset what alerts say and when you get one? Your link stays.";

    internal override void Restore(VigilConfig c)
    {
        c.TellWrongTry = c.TellTouched = c.TellLocked = c.TellUnlocked = false;
        (c.AlertName, c.AlertText, c.AlertPing) = (null, null, AlertPing.Nobody);
    }

    private protected override void Fill()
    {
        if (Link.IsReadOnly || !Link.IsKeyboardFocused) ShowLink();
        Details.Visibility = Config.AlertProtected is null ? Visibility.Collapsed : Visibility.Visible;
    }

    internal override void Leave()
    {
        base.Leave();
        SaveLink();
    }

    private static bool Usable(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Contains('.');

    private void ShowLink()
    {
        string? link = ConfigStore.ReadAlertUrl(Config);
        bool was = Filling;
        Filling = true;
        if (link is not null) Link.Text = DiscordLink.Mask(link);
        else if (Link.IsReadOnly) Link.Clear();
        Link.IsReadOnly = link is not null;
        Filling = was;
        RemoveLink.Visibility = link is null ? Visibility.Collapsed : Visibility.Visible;
        ShowHow.Visibility = link is null ? Visibility.Visible : Visibility.Collapsed;
        Details.Visibility = link is null ? Visibility.Collapsed : Visibility.Visible;
        LinkRow.Last = link is null;
        Judge(left: true);
    }

    private void Judge(bool left)
    {
        string url = Link.IsReadOnly ? ConfigStore.ReadAlertUrl(Config) ?? "" : Link.Text.Trim();
        bool ok = Usable(url);
        bool bad = url.Length > 0 && !ok && (left || !"https://".StartsWith(url[..Math.Min(url.Length, 8)], StringComparison.OrdinalIgnoreCase));
        Fx.SetBad(Link, bad);
        Test.IsEnabled = ok;
        string more = !Config.CameraOn ? "Turn on the camera, and it comes with a photo." : (Config.SendPhoto, Config.SendVideo) switch
        {
            (true, true) => "It comes with a photo and the video.",
            (true, false) => "It comes with a photo.",
            (false, true) => "It comes with the video.",
            _ => "",
        };
        if (bad) LinkNote.Say("The link needs to start with https://", NoteKind.Bad);
        else if (!ok) LinkNote.Clear();
        else if (Alerts.DiscordLink(url) is not null) LinkNote.Say(("You'll get a message on Discord. " + more).Trim());
        else if (new Uri(url).Host.Contains("ntfy", StringComparison.OrdinalIgnoreCase)) LinkNote.Say(("You'll get a message on ntfy. " + more).Trim());
        else LinkNote.Say("Not Discord or ntfy, so it only gets the message.");
    }

    private void SaveLink()
    {
        typed.Stop();
        string url = Link.Text.Trim();
        if (Session is null || Link.IsReadOnly || !Usable(url) || url == ConfigStore.ReadAlertUrl(Config)) return;
        if (Change(c => ConfigStore.WriteAlertUrl(c, url))) Details.Load();
    }

    private async Task TestAsync()
    {
        SaveLink();
        ShowLink();
        if (ConfigStore.ReadAlertUrl(Config) is not { } link) return;
        Test.IsEnabled = false;
        Test.Content = "Sending";
        LinkNote.Say("Sending a test message.");
        Alerts.Use(Config);
        bool ok = await Alerts.SendAsync(link, "Test", "Alerts are working.", urgent: false);
        Test.Content = "Send a test";
        Test.IsEnabled = true;
        LinkNote.Say(ok ? "Sent. Check that it arrived." : "Couldn't send it. Check the link and your connection.", ok ? NoteKind.Good : NoteKind.Bad);
    }
}
