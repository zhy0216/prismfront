using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Prismfront;

internal sealed record RankedProfile(string Address, string Name)
{
    public const string PublicServer = "wss://playprismfront.com";

    public static RankedProfile Load(string directory)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<RankedProfile>(File.ReadAllBytes(Path.Combine(directory, "last.json")));
            if (saved?.Name != null && saved.Address != null && RankedProtocol.ValidName(saved.Name)) return saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        string address = OperatingSystem.IsBrowser() ? PublicServer : $"127.0.0.1:{RankedProtocol.Port}";
        return new(address, $"玩家{RandomNumberGenerator.GetInt32(100000, 1000000)}");
    }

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

    // The key is scoped to a normalized server URL and nickname. It is saved before
    // registration so an interrupted first connection cannot strand the player.
    public string Key(string directory)
    {
        if (!RankedProtocol.ValidName(Name)) throw new InvalidDataException(RankedProtocol.NameHint);
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Endpoint() + "\n" + Name.ToUpperInvariant())));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, id + ".key");
        if (!File.Exists(path))
        {
            string temp = Path.Combine(directory, Path.GetRandomFileName());
            try
            {
                var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
                if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using (var file = new FileStream(temp, options)) file.Write(RandomNumberGenerator.GetBytes(32));
                try { File.Move(temp, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally { File.Delete(temp); }
        }
        byte[] key = File.ReadAllBytes(path);
        if (key.Length != 32) throw new InvalidDataException("本机登录凭据损坏，请恢复备份或更换昵称");
        return Convert.ToHexString(key);
    }

    public void Remember(string directory) =>
        File.WriteAllBytes(Path.Combine(directory, "last.json"), JsonSerializer.SerializeToUtf8Bytes(this));
}
