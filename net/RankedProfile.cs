using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Prismfront;

internal sealed record RankedProfile(string Address, string Name)
{
    public const string PublicServer = "wss://playprismfront.com";

    private static RankedProfile? Read(string path)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<RankedProfile>(File.ReadAllBytes(path));
            if (saved?.Name != null && saved.Address != null && RankedProtocol.ValidName(saved.Name))
            {
                saved.Endpoint();
                return saved;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
        return null;
    }

    public static RankedProfile? Last(string directory) => Read(Path.Combine(directory, "last.json"));

    public static RankedProfile Guest(string? address = null) =>
        new(address ?? (OperatingSystem.IsBrowser() ? PublicServer : $"127.0.0.1:{RankedProtocol.Port}"),
            $"玩家{RandomNumberGenerator.GetInt32(100000, 1000000)}");

    public string Endpoint()
    {
        bool bare = !Address.Contains("://", StringComparison.Ordinal);
        if (Uri.TryCreate(bare ? "ws://" + Address : Address, UriKind.Absolute, out var uri)
            && uri.Scheme is "ws" or "wss" && uri.UserInfo == "" && uri.Host != "" && uri.Port > 0
            && uri.Query == "" && uri.Fragment == "" && uri.AbsolutePath is "/" or RankedProtocol.Path)
        {
            var url = new UriBuilder(uri) { Path = RankedProtocol.Path };
            if (bare && uri.IsDefaultPort && !Address.Split('/')[0].EndsWith(":80", StringComparison.Ordinal))
                url.Port = RankedProtocol.Port;
            return url.Uri.AbsoluteUri;
        }
        throw new InvalidDataException("请填写主机地址、IP:端口或 wss:// 域名");
    }

    public string EmailEndpoint()
    {
        var url = new Uri(Endpoint());
        if (url.Scheme != "wss" && !url.IsLoopback)
            throw new InvalidDataException("邮箱登录需要 wss:// 加密地址或本机服务器");
        return url.AbsoluteUri;
    }

    private static string Id(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public string BasePath(string directory) => Path.Combine(directory, Id(Endpoint() + "\n" + Name.ToUpperInvariant()));
    private string LastGuestPath(string directory) => Path.Combine(directory, Id(Endpoint()) + ".guest.json");

    public bool Saved(string directory) =>
        HasSession(directory) || File.Exists(BasePath(directory) + ".key");

    public bool HasSession(string directory) => File.Exists(BasePath(directory) + ".session");

    // Only an existing guest needs proof of ownership. A new player can be
    // created during verification without writing a throwaway key to disk.
    public string BindingKey(string directory)
    {
        string path = BasePath(directory) + ".key";
        return File.Exists(path) ? Convert.ToHexString(File.ReadAllBytes(path)) : RandomNumberGenerator.GetHexString(64);
    }

    private static void WriteKey(string path, byte[] key, bool replace)
    {
        string temp = path + "." + Path.GetRandomFileName();
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var file = new FileStream(temp, options)) file.Write(key);
            try { File.Move(temp, path, replace); }
            catch (IOException) when (!replace && File.Exists(path)) { }
        }
        finally { File.Delete(temp); }
    }

    // Keep the old guest path. Write before registration so a dropped first
    // connection cannot strand the player.
    public string Key(string directory, bool sessionOnly = false)
    {
        if (!RankedProtocol.ValidName(Name)) throw new InvalidDataException(RankedProtocol.NameHint);
        string prefix = BasePath(directory);
        string path = prefix + ".session";
        if (File.Exists(path)) EmailEndpoint();
        else
        {
            if (sessionOnly) throw new InvalidDataException("请先登录邮箱账号再同步牌组");
            Directory.CreateDirectory(directory);
            path = prefix + ".key";
            if (!File.Exists(path))
            {
                WriteKey(path, RandomNumberGenerator.GetBytes(32), replace: false);
                if (OperatingSystem.IsBrowser()) Godot.JavaScriptBridge.ForceFsSync();
            }
        }
        byte[] key = File.ReadAllBytes(path);
        if (key.Length != 32) throw new InvalidDataException("本机登录凭据损坏，请恢复备份或更换昵称");
        return Convert.ToHexString(key);
    }

    public void SaveSession(string directory, string key)
    {
        EmailEndpoint();
        Directory.CreateDirectory(directory);
        string prefix = BasePath(directory);
        WriteKey(prefix + ".session", Convert.FromHexString(key), replace: true);
        File.Delete(prefix + ".key");
        Remember(directory, newSession: true);
    }

    public void Remember(string directory, bool newSession = false)
    {
        if (!newSession && Last(directory) == this && (HasSession(directory) || File.Exists(LastGuestPath(directory)))) return;
        byte[] profile = JsonSerializer.SerializeToUtf8Bytes(this);
        if (!HasSession(directory)) File.WriteAllBytes(LastGuestPath(directory), profile);
        File.WriteAllBytes(Path.Combine(directory, "last.json"), profile);
        if (OperatingSystem.IsBrowser()) Godot.JavaScriptBridge.ForceFsSync();
    }

    public RankedProfile ForgetSession(string directory)
    {
        File.Delete(BasePath(directory) + ".session");
        var guest = Read(LastGuestPath(directory));
        if (guest != null && guest.Endpoint() == Endpoint() && File.Exists(guest.BasePath(directory) + ".key"))
        {
            guest.Remember(directory);
            return guest;
        }
        File.Delete(Path.Combine(directory, "last.json"));
        if (OperatingSystem.IsBrowser()) Godot.JavaScriptBridge.ForceFsSync();
        return Guest(Address);
    }
}

// Only a live match can create this shortcut. last.json may refer to a failed
// login or another player using the same machine. Keys stay in their own files.
internal sealed record RankedResume(RankedProfile Profile, DateTimeOffset Until, bool Custom = false)
{
    public static RankedResume? Load(string directory)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<RankedResume>(File.ReadAllBytes(Path.Combine(directory, "match.json")));
            if (saved?.Profile is { Name: not null, Address: not null } profile &&
                RankedProtocol.ValidName(profile.Name) && saved.Until > DateTimeOffset.UtcNow)
            {
                profile.Endpoint();
                return saved;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
        return null;
    }

    public static void Save(string directory, RankedResume? resume)
    {
        try
        {
            string path = Path.Combine(directory, "match.json");
            if (resume == null) File.Delete(path);
            else File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(resume));
            if (OperatingSystem.IsBrowser()) Godot.JavaScriptBridge.ForceFsSync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Godot.GD.PushWarning("无法更新对战重连信息 " + ex.Message);
        }
    }
}
