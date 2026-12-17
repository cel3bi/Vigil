using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vigil.Core;

internal enum PinCheck { Correct, Wrong, Unavailable }

internal sealed class PinRecord
{
    [JsonPropertyName("alg")] public string Algorithm { get; set; } = "PBKDF2-SHA256";
    [JsonPropertyName("iter")] public int Iterations { get; set; }
    [JsonPropertyName("salt")] public string Salt { get; set; } = "";
    [JsonPropertyName("hash")] public string Hash { get; set; } = "";

    [JsonPropertyName("sealed")] public bool Sealed { get; set; }
}

internal sealed class VigilConfig
{
    [JsonPropertyName("onboarded")] public bool Onboarded { get; set; }

    [JsonPropertyName("credential")] public CredentialKind Credential { get; set; } = CredentialKind.Pin;
    [JsonPropertyName("pin")] public PinRecord? Pin { get; set; }

    [JsonPropertyName("keyboard")] public string? Keyboard { get; set; }

    [JsonPropertyName("secretLength")] public int SecretLength { get; set; }

    [JsonPropertyName("secondLength")] public int SecondLength { get; set; }

    internal int UnlocksAt => AutoUnlock && Credential == CredentialKind.Pin && SecretLength >= ConfigStore.MinPinLength
        && (SecondPin is null || SecondLength > 0 && SecondLength <= SecretLength) ? SecretLength : 0;

    [JsonPropertyName("autoUnlock")] public bool AutoUnlock { get; set; }

    [JsonPropertyName("hideTyping")] public bool HideTyping { get; set; }

    [JsonPropertyName("secondPin")] public PinRecord? SecondPin { get; set; }

    [JsonPropertyName("attempts")] public int Attempts { get; set; } = 3;
    [JsonPropertyName("countdown")] public int CountdownSeconds { get; set; } = 60;
    [JsonPropertyName("expiry")] public ExpiryAction Expiry { get; set; } = ExpiryAction.LockWindows;

    [JsonPropertyName("onUsb")] public TriggerAction OnUsb { get; set; }

    [JsonPropertyName("onUnplugged")] public TriggerAction OnUnplugged { get; set; }

    [JsonPropertyName("alarmSound")] public bool AlarmSound { get; set; } = true;

    [JsonPropertyName("alarmVolume")] public int AlarmVolume { get; set; } = 100;

    [JsonPropertyName("alarmHolds")] public bool AlarmHolds { get; set; } = true;

    [JsonPropertyName("alarmRises")] public bool AlarmRises { get; set; }

    [JsonPropertyName("alarmDelay")] public int AlarmDelay { get; set; }

    [JsonPropertyName("alarmFlash")] public bool AlarmFlash { get; set; } = true;

    [JsonPropertyName("alarmScreens")] public AlarmScreens AlarmScreens { get; set; }

    [JsonPropertyName("alarmMonitors")] public List<string> AlarmMonitors { get; set; } = [];

    [JsonPropertyName("flashColor")] public string? FlashColor { get; set; }

    [JsonPropertyName("flashesPerSecond")] public int FlashesPerSecond { get; set; } = 1;

    [JsonPropertyName("alarmPicture")] public string? AlarmPicture { get; set; }

    [JsonPropertyName("alarmHeadline")] public string? AlarmHeadline { get; set; }

    [JsonPropertyName("alarmMessage")] public string? AlarmMessage { get; set; }

    [JsonPropertyName("alarmBigHeadline")] public bool AlarmBigHeadline { get; set; }

    [JsonPropertyName("alarmNumber")] public bool AlarmNumber { get; set; } = true;

    [JsonPropertyName("alarmTells")] public bool AlarmTells { get; set; } = true;

    [JsonPropertyName("alarmWordsEverywhere")] public bool AlarmWordsEverywhere { get; set; }

    [JsonPropertyName("alarmTone")] public string AlarmTone { get; set; } = Tones.Default;

    [JsonPropertyName("alarmClip")] public string? AlarmClip { get; set; }

    [JsonPropertyName("alarmLevel")] public int AlarmLevel { get; set; } = 100;
    [JsonPropertyName("voiceLevel")] public int VoiceLevel { get; set; } = 100;

    [JsonPropertyName("alarmWaits")] public bool AlarmWaits { get; set; }

    [JsonPropertyName("voice")] public AlarmVoice Voice { get; set; } = AlarmVoice.Spoken;

    [JsonPropertyName("voiceEvery")] public int VoiceEvery { get; set; }

    [JsonPropertyName("voiceClip")] public string? VoiceClip { get; set; }

    [JsonPropertyName("voiceText")] public string? VoiceText { get; set; }

    [JsonPropertyName("voiceName")] public string? VoiceName { get; set; }

    [JsonPropertyName("voiceRate")] public int VoiceRate { get; set; }

    [JsonPropertyName("countSound")] public CountSound CountSound { get; set; } = CountSound.Spoken;

    [JsonPropertyName("countClip")] public string? CountClip { get; set; }

    [JsonPropertyName("countClipZero")] public double CountClipZero { get; set; } = 10;

    [JsonPropertyName("cameraOn")] public bool CameraOn { get; set; }

    [JsonPropertyName("sendPhoto")] public bool SendPhoto { get; set; } = true;
    [JsonPropertyName("sendVideo")] public bool SendVideo { get; set; } = true;

    [JsonPropertyName("photos")] public int Photos { get; set; } = 1;

    [JsonPropertyName("tellWrongTry")] public bool TellWrongTry { get; set; }
    [JsonPropertyName("tellTouched")] public bool TellTouched { get; set; }
    [JsonPropertyName("tellLocked")] public bool TellLocked { get; set; }
    [JsonPropertyName("tellUnlocked")] public bool TellUnlocked { get; set; }

    [JsonPropertyName("alertName")] public string? AlertName { get; set; }

    [JsonPropertyName("alertText")] public string? AlertText { get; set; }

    [JsonPropertyName("alertPing")] public AlertPing AlertPing { get; set; }

    [JsonPropertyName("keepRecordings")] public bool KeepRecordings { get; set; } = true;

    [JsonPropertyName("copyDir")] public string? CopyDir { get; set; }

    [JsonPropertyName("keepDays")] public int KeepDays { get; set; }

    [JsonPropertyName("monitors")] public List<MonitorSetting> Monitors { get; set; } = [];

    [JsonPropertyName("promptMonitor")] public string? PromptMonitor { get; set; }

    [JsonPropertyName("theme")] public string Theme { get; set; } = "vigil";

    [JsonPropertyName("accent")] public string? Accent { get; set; }
    [JsonPropertyName("alarmColor")] public string? AlarmColor { get; set; }

    [JsonPropertyName("blackBackground")] public bool BlackBackground { get; set; }
    [JsonPropertyName("showClock")] public bool ShowClock { get; set; } = true;
    [JsonPropertyName("showDate")] public bool ShowDate { get; set; } = true;

    [JsonPropertyName("backdrop")] public string? Backdrop { get; set; }

    [JsonPropertyName("backdropDim")] public int BackdropDim { get; set; } = 50;

    [JsonPropertyName("note")] public string? Note { get; set; }

    [JsonPropertyName("clockPlace")] public ClockPlace ClockPlace { get; set; }
    [JsonPropertyName("clockHours")] public ClockHours ClockHours { get; set; }
    [JsonPropertyName("clockSeconds")] public bool ClockSeconds { get; set; }

    [JsonPropertyName("textSize")] public int TextSize { get; set; } = 100;

    [JsonPropertyName("idlePicture")] public string? IdlePicture { get; set; }

    [JsonPropertyName("autoLock")] public int AutoLockMinutes { get; set; }

    [JsonPropertyName("hotkey")] public string Hotkey { get; set; } = "Ctrl+Alt+L";

    [JsonPropertyName("keepAwake")] public bool KeepAwake { get; set; } = true;

    [JsonPropertyName("remote")] public bool RemoteControl { get; set; }

    [JsonPropertyName("alert")] public string? AlertProtected { get; set; }

    [JsonPropertyName("bot")] public string? BotProtected { get; set; }

    [JsonPropertyName("botApp")] public string? BotApp { get; set; }

    [JsonPropertyName("idleSeconds")] public int IdleSeconds { get; set; } = 10;

    [JsonPropertyName("camera")] public string CameraDevice { get; set; } = "";

    [JsonPropertyName("captureDir")] public string? CaptureDir { get; set; }

    [JsonIgnore] public bool HasPin => Pin is { Hash.Length: > 0 };
}

internal static class ConfigStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new LenientEnumConverter() } };
    internal const int MinPinLength = 6, MaxPinLength = 32, MinPasswordLength = 8, MaxPasswordLength = 64;
    private const int Iterations = 600_000;
    private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("Vigil.alert.v1"), BotEntropy = Encoding.UTF8.GetBytes("Vigil.bot.v1");

    internal static VigilConfig Load()
    {
        try
        {
            if (File.Exists(Paths.ConfigFile)) return Parse(File.ReadAllText(Paths.ConfigFile));
        }
        catch (JsonException ex)
        {
            Log.Write("Settings file damaged: " + ex.Message);
            try { File.Copy(Paths.ConfigFile, Paths.ConfigFile + ".damaged", overwrite: true); } catch { }
        }
        catch (Exception ex)
        {
            Log.Write("Config unreadable: " + ex.GetType().Name);
        }
        return new VigilConfig();
    }

    internal static VigilConfig Latest(VigilConfig had)
    {
        var saved = Load();
        return saved.HasPin || !had.HasPin ? saved : Clone(had);
    }

    internal static VigilConfig Parse(string json)
    {
        var config = JsonSerializer.Deserialize<VigilConfig>(json, Json) ?? new VigilConfig();
        SettingsRules.Normalize(config);
        return config;
    }

    internal static string ToJson(VigilConfig config) => JsonSerializer.Serialize(config, Json);

    internal static void Save(VigilConfig config)
    {
        SettingsRules.Normalize(config);
        string tmp = Paths.ConfigFile + ".new";
        using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(f, config, Json);
            f.Flush(flushToDisk: true);
        }
        File.Move(tmp, Paths.ConfigFile, overwrite: true);
    }

    internal static VigilConfig Clone(VigilConfig config) =>
        JsonSerializer.Deserialize<VigilConfig>(JsonSerializer.Serialize(config, Json), Json)!;

    private static readonly byte[] PinEntropy = Encoding.UTF8.GetBytes("Vigil.pin.v1");

    internal static void SetSecret(VigilConfig config, CredentialKind kind, string secret, string? keyboard = null)
    {
        config.Keyboard = kind == CredentialKind.Password ? keyboard ?? Typist.CurrentKeyboard() : null;
        config.Pin = HashPin(secret);
        if (kind != config.Credential) config.SecondPin = null;
        config.Credential = kind;
        config.SecretLength = kind == CredentialKind.Pin ? secret.Length : 0;
    }

    internal static bool SetSecond(VigilConfig config, string? secret)
    {
        if (secret is null) { config.SecondPin = null; config.SecondLength = 0; return true; }
        if (CheckPin(config, secret) == PinCheck.Correct) return false;
        config.SecondPin = HashPin(secret);
        config.SecondLength = config.Credential == CredentialKind.Pin ? secret.Length : 0;
        return true;
    }

    internal static PinRecord HashPin(string pin)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin), salt, Iterations, HashAlgorithmName.SHA256, 32);
        var record = new PinRecord { Iterations = Iterations, Salt = Convert.ToBase64String(salt) };
        try
        {
            record.Hash = Convert.ToBase64String(ProtectedData.Protect(hash, PinEntropy, DataProtectionScope.CurrentUser));
            record.Sealed = true;
        }
        catch (Exception ex)
        {
            Log.Write("DPAPI unavailable, PIN hash stored unsealed: " + ex.GetType().Name);
            record.Hash = Convert.ToBase64String(hash);
        }
        CryptographicOperations.ZeroMemory(hash);
        return record;
    }

    internal static PinCheck CheckPin(VigilConfig config, string pin)
    {
        if (pin.Length == 0) return PinCheck.Wrong;
        return config.Pin is { Hash.Length: > 0 } record ? CheckRecord(record, pin) : PinCheck.Unavailable;
    }

    internal static PinCheck CheckRecord(PinRecord record, string pin)
    {
        if (pin.Length == 0) return PinCheck.Wrong;
        byte[] expected, salt;
        try
        {
            salt = Convert.FromBase64String(record.Salt);
            byte[] stored = Convert.FromBase64String(record.Hash);
            expected = record.Sealed ? ProtectedData.Unprotect(stored, PinEntropy, DataProtectionScope.CurrentUser) : stored;
            if (expected.Length == 0 || record.Iterations <= 0) throw new FormatException();
        }
        catch (Exception ex)
        {
            Log.Write("Stored PIN unreadable: " + ex.GetType().Name);
            return PinCheck.Unavailable;
        }
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin), salt, record.Iterations, HashAlgorithmName.SHA256, expected.Length);
        bool ok = CryptographicOperations.FixedTimeEquals(actual, expected);
        CryptographicOperations.ZeroMemory(actual);
        CryptographicOperations.ZeroMemory(expected);
        return ok ? PinCheck.Correct : PinCheck.Wrong;
    }

    internal static bool PinReadable(VigilConfig config)
    {
        if (config.Pin is not { Hash.Length: > 0 } record) return false;
        try
        {
            byte[] hash = Convert.FromBase64String(record.Hash);
            if (record.Sealed) hash = ProtectedData.Unprotect(hash, PinEntropy, DataProtectionScope.CurrentUser);
            bool ok = hash.Length == 32 && record.Iterations > 0 && Convert.FromBase64String(record.Salt).Length >= 8;
            CryptographicOperations.ZeroMemory(hash);
            return ok;
        }
        catch (Exception ex)
        {
            Log.Write("Stored PIN unreadable: " + ex.GetType().Name);
            return false;
        }
    }

    internal static string? ReadAlertUrl(VigilConfig config)
    {
        if (string.IsNullOrEmpty(config.AlertProtected)) return null;
        try
        {
            byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(config.AlertProtected), DpapiEntropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return null;
        }
    }

    internal static string? ReadBotToken(VigilConfig config)
    {
        if (string.IsNullOrEmpty(config.BotProtected)) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(config.BotProtected), BotEntropy, DataProtectionScope.CurrentUser)); }
        catch { return null; }
    }

    internal static void WriteBotToken(VigilConfig config, string? token, string? app)
    {
        config.BotProtected = string.IsNullOrWhiteSpace(token) ? null
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token.Trim()), BotEntropy, DataProtectionScope.CurrentUser));
        config.BotApp = config.BotProtected is null ? null : app;
    }

    internal static void WriteAlertUrl(VigilConfig config, string? url)
    {
        config.AlertProtected = string.IsNullOrWhiteSpace(url)
            ? null
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(url.Trim()), DpapiEntropy, DataProtectionScope.CurrentUser));
    }
}
