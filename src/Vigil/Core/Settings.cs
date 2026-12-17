using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vigil.Core;

internal enum CredentialKind { Pin, Password }

internal enum ExpiryAction
{
    KeepAlarm,
    LockWindows,
    SignOut,
    ShutDown
}

internal enum MonitorMode
{
    Black,
    PowerOff,
    Leave,
    Clock,
    Picture
}

internal enum TriggerAction { Nothing, Alert, Alarm }

internal enum AlertPing { Nobody, Here, Everyone }

internal enum ClockPlace { Corner, Center }

internal enum ClockHours { System, Twelve, TwentyFour }

internal enum AlarmScreens
{
    All,
    Main,
    Chosen
}

internal enum AlarmVoice { None, Clip, Spoken }

internal enum CountSound { Beeps, Spoken, Clip, None }

internal sealed class MonitorSetting
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("mode")] public MonitorMode Mode { get; set; }
}

internal enum SettingsGroup { Security, Alarm, Monitors, Appearance, General, CustomAlarm }

internal static class SettingsRules
{
    internal const int MinCountdown = 30, MaxCountdown = 600;
    internal const int MinAttempts = 1, MaxAttempts = 10;
    internal const int MinIdle = 5, MaxIdle = 300;
    internal const int MaxHeadline = 60, MaxMessage = 160, MaxVoiceText = 300, MaxNote = 120, MaxAlertName = 40, MaxAlertText = 300;
    internal const int MaxAutoLock = 240, MaxAlarmDelay = 15;

    internal static void Normalize(VigilConfig c)
    {
        c.CountdownSeconds = Math.Clamp(c.CountdownSeconds, MinCountdown, MaxCountdown);
        c.Attempts = Math.Clamp(c.Attempts, MinAttempts, MaxAttempts);
        c.IdleSeconds = Math.Clamp(c.IdleSeconds, MinIdle, MaxIdle);
        c.AlarmVolume = Math.Clamp(c.AlarmVolume, 0, 100);
        c.Monitors ??= [];
        c.Monitors.RemoveAll(m => m is null || string.IsNullOrWhiteSpace(m.Id));
        if (Themes.Find(c.Theme) is null) c.Theme = Themes.Default.Id;
        if (!Themes.TryParse(c.Accent, out _)) c.Accent = null;
        if (!Themes.TryParse(c.AlarmColor, out _)) c.AlarmColor = null;
        c.CameraDevice ??= "";
        if (!Themes.TryParse(c.FlashColor, out _)) c.FlashColor = null;
        c.FlashesPerSecond = Math.Clamp(c.FlashesPerSecond, 1, 2);
        c.AlarmMonitors ??= [];
        c.AlarmMonitors.RemoveAll(string.IsNullOrWhiteSpace);
        c.AlarmHeadline = Words(c.AlarmHeadline, MaxHeadline);
        c.AlarmMessage = Words(c.AlarmMessage, MaxMessage);
        c.VoiceText = Words(c.VoiceText, MaxVoiceText);
        c.VoiceRate = Math.Clamp(c.VoiceRate, -5, 5);
        c.AlarmTone = (Tones.Find(c.AlarmTone) ?? Tones.All[0]).Id;
        c.AlarmLevel = Math.Clamp(c.AlarmLevel, 10, 100);
        c.VoiceLevel = Math.Clamp(c.VoiceLevel, 10, 100);
        c.VoiceEvery = c.VoiceEvery <= 0 ? 0 : Math.Clamp(c.VoiceEvery, 3, 120);
        c.KeepDays = Math.Clamp(c.KeepDays, 0, 3650);
        c.AlarmDelay = Math.Clamp(c.AlarmDelay, 0, MaxAlarmDelay);
        c.Photos = Math.Clamp(c.Photos, 1, 5);
        c.AlertName = Words(c.AlertName, MaxAlertName);
        c.AlertText = Words(c.AlertText, MaxAlertText);
        c.Note = Words(c.Note, MaxNote);
        c.Backdrop = AlarmFiles.Name(c.Backdrop);
        c.IdlePicture = AlarmFiles.Name(c.IdlePicture);
        c.BackdropDim = Math.Clamp(c.BackdropDim, 0, 90);
        c.TextSize = new[] { 100, 125, 150, 175 }.MinBy(n => Math.Abs(n - c.TextSize));
        c.AutoLockMinutes = Math.Clamp(c.AutoLockMinutes, 0, MaxAutoLock);
        c.Hotkey = Core.Hotkey.Parse(c.Hotkey)?.ToString() ?? "Ctrl+Alt+L";
        if (c.Credential != CredentialKind.Pin) c.AutoUnlock = false;
        if (string.IsNullOrWhiteSpace(c.CopyDir)) c.CopyDir = null;
        if (c.BotProtected is null) c.BotApp = null;
        c.CountClipZero = double.IsFinite(c.CountClipZero) ? Math.Clamp(c.CountClipZero, 1, 25) : 10;
        c.AlarmClip = AlarmFiles.Name(c.AlarmClip);
        c.VoiceClip = AlarmFiles.Name(c.VoiceClip);
        c.CountClip = AlarmFiles.Name(c.CountClip);
        c.AlarmPicture = AlarmFiles.Name(c.AlarmPicture);
    }

    private static string? Words(string? text, int most)
    {
        if (text is null) return null;
        text = string.Join(' ', new string(text.Select(ch => char.IsControl(ch) ? ' ' : ch).ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > most) text = text[..(char.IsHighSurrogate(text[most - 1]) ? most - 1 : most)];
        return text.Length == 0 ? null : text;
    }

    internal static void Reset(VigilConfig c, SettingsGroup group)
    {
        var d = new VigilConfig();
        switch (group)
        {
            case SettingsGroup.Security:
                c.Attempts = d.Attempts;
                c.CountdownSeconds = d.CountdownSeconds;
                c.Expiry = d.Expiry;
                (c.AutoUnlock, c.HideTyping, c.OnUsb, c.OnUnplugged) = (d.AutoUnlock, d.HideTyping, d.OnUsb, d.OnUnplugged);
                break;
            case SettingsGroup.Alarm:
                c.AlarmSound = d.AlarmSound;
                c.AlarmVolume = d.AlarmVolume;
                (c.AlarmHolds, c.AlarmRises, c.AlarmDelay, c.Photos) = (d.AlarmHolds, d.AlarmRises, d.AlarmDelay, d.Photos);
                (c.TellWrongTry, c.TellTouched, c.TellLocked, c.TellUnlocked) = (d.TellWrongTry, d.TellTouched, d.TellLocked, d.TellUnlocked);
                (c.AlertName, c.AlertText, c.AlertPing) = (null, null, d.AlertPing);
                c.CameraOn = d.CameraOn;
                c.CameraDevice = d.CameraDevice;
                c.CaptureDir = d.CaptureDir;
                (c.SendPhoto, c.SendVideo, c.KeepRecordings, c.CopyDir, c.KeepDays) = (d.SendPhoto, d.SendVideo, d.KeepRecordings, d.CopyDir, d.KeepDays);
                break;
            case SettingsGroup.CustomAlarm:
                c.AlarmColor = c.FlashColor = null;
                c.AlarmFlash = d.AlarmFlash;
                c.FlashesPerSecond = d.FlashesPerSecond;
                c.AlarmScreens = d.AlarmScreens;
                c.AlarmMonitors = [];
                c.AlarmPicture = c.AlarmHeadline = c.AlarmMessage = null;
                c.AlarmBigHeadline = d.AlarmBigHeadline;
                c.AlarmNumber = d.AlarmNumber;
                c.AlarmTells = d.AlarmTells;
                c.AlarmWordsEverywhere = d.AlarmWordsEverywhere;
                c.AlarmClip = c.VoiceClip = c.VoiceText = c.VoiceName = c.CountClip = null;
                (c.AlarmTone, c.AlarmLevel, c.VoiceLevel, c.AlarmWaits, c.VoiceEvery) = (d.AlarmTone, d.AlarmLevel, d.VoiceLevel, d.AlarmWaits, d.VoiceEvery);
                c.Voice = d.Voice;
                c.VoiceRate = d.VoiceRate;
                c.CountSound = d.CountSound;
                c.CountClipZero = d.CountClipZero;
                break;
            case SettingsGroup.Monitors:
                c.Monitors = [];
                c.PromptMonitor = c.IdlePicture = null;
                c.IdleSeconds = d.IdleSeconds;
                break;
            case SettingsGroup.Appearance:
                c.Theme = d.Theme;
                c.Accent = null;
                c.BlackBackground = d.BlackBackground;
                c.ShowClock = d.ShowClock;
                c.ShowDate = d.ShowDate;
                (c.Backdrop, c.BackdropDim, c.Note) = (null, d.BackdropDim, null);
                (c.ClockPlace, c.ClockHours, c.ClockSeconds, c.TextSize) = (d.ClockPlace, d.ClockHours, d.ClockSeconds, d.TextSize);
                break;
            case SettingsGroup.General:
                c.KeepAwake = d.KeepAwake;
                c.RemoteControl = d.RemoteControl;
                c.AutoLockMinutes = d.AutoLockMinutes;
                c.Hotkey = d.Hotkey;
                break;
        }
        Normalize(c);
    }

    internal static string? Problem(CredentialKind kind, string text)
    {
        if (kind == CredentialKind.Pin)
        {
            if (text.Any(ch => !char.IsAsciiDigit(ch))) return "A PIN is digits only.";
            if (text.Length < ConfigStore.MinPinLength) return $"Use at least {ConfigStore.MinPinLength} digits.";
            if (text.Length > ConfigStore.MaxPinLength) return $"Use at most {ConfigStore.MaxPinLength} digits.";
            if (text.Distinct().Count() == 1) return "Don't use the same digit all the way through.";
            if (IsRun(text)) return "Don't use digits in a row, like 123456.";
            return null;
        }
        if (text.Length < ConfigStore.MinPasswordLength) return $"Use at least {ConfigStore.MinPasswordLength} characters.";
        if (text.Length > ConfigStore.MaxPasswordLength) return $"Use at most {ConfigStore.MaxPasswordLength} characters.";
        if (text.Trim().Length != text.Length) return "Don't start or end with a space.";
        if (text.Any(char.IsControl) || text.Any(char.IsSurrogate)) return "Use letters, numbers, spaces and ordinary symbols.";
        if (text.Distinct().Count() < 3) return "Use more than a couple of different characters.";
        if (!Typist.CanType(text)) return "Use characters your keyboard types with a single key press.";
        return null;
    }

    private static bool IsRun(string digits)
    {
        int step = digits[1] - digits[0];
        if (step is not (1 or -1)) return false;
        for (int i = 1; i < digits.Length; i++)
            if (digits[i] - digits[i - 1] != step) return false;
        return true;
    }
}

internal sealed class LenientEnumConverter : JsonConverterFactory
{
    public override bool CanConvert(Type type) => type.IsEnum;

    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Of<>).MakeGenericType(type))!;

    private sealed class Of<T> : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String && Enum.TryParse<T>(reader.GetString(), ignoreCase: true, out var value) && Enum.IsDefined(value)) return value;
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) reader.Skip();
            return default;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    }
}

internal static class StartupEntry
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static bool pretend;

    internal static bool Enabled
    {
        get
        {
            if (TestMode.On) return pretend;
            try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Vigil") is string; }
            catch { return false; }
        }
        set
        {
            if (TestMode.On) { pretend = value; return; }
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
                if (value) k.SetValue("Vigil", $"\"{(SelfInstall.IsInstalled ? SelfInstall.ExePath : Environment.ProcessPath)}\" --startup");
                else k.DeleteValue("Vigil", throwOnMissingValue: false);
            }
            catch (Exception ex) { Log.Write("Startup entry: " + ex.GetType().Name); }
        }
    }
}
