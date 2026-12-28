using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace FirstChat;

public record ReleaseInfo(string Tag, string Page, string Notes, Uri Url, string Digest, long Size)
{
    static readonly HttpClient web = new() { Timeout = TimeSpan.FromMinutes(10), DefaultRequestHeaders = { { "User-Agent", "FirstChat-Desktop/1.0.1-beta.1" } } };
    const string Repo = "arafatislam41/FirstChat-Desktop";
    internal static bool IsUpgrade(string tag,bool includeBeta)
    {
        var match=Regex.Match(tag,@"^v(\d+\.\d+\.\d+)(?:-beta\.(\d+))?$");
        if(!match.Success || !includeBeta && match.Groups[2].Success ||
            !Version.TryParse(match.Groups[1].Value,out var candidate)) return false;
        int? candidateBeta=match.Groups[2].Success ? int.Parse(match.Groups[2].Value) : null;
        var info=System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(ReleaseInfo).Assembly)?.InformationalVersion ?? "";
        var currentMatch=Regex.Match(info,@"^(\d+\.\d+\.\d+)(?:-beta\.(\d+))?");
        Version current;
        int? currentBeta=null;
        if(currentMatch.Success && Version.TryParse(currentMatch.Groups[1].Value,out var parsed))
        {
            current=parsed;
            if(currentMatch.Groups[2].Success) currentBeta=int.Parse(currentMatch.Groups[2].Value);
        }
        else
        {
            var asm=typeof(ReleaseInfo).Assembly.GetName().Version!;
            current=new Version(asm.Major,asm.Minor,asm.Build);
        }
        int cmp=candidate.CompareTo(current);
        if(cmp!=0) return cmp>0;
        if(currentBeta==null) return false;
        return candidateBeta==null || candidateBeta>currentBeta;
    }
    public static async Task<ReleaseInfo?> Check(bool beta)
    {
        using var data = JsonDocument.Parse(await web.GetStringAsync($"https://api.github.com/repos/{Repo}/releases"));
        foreach (var r in data.RootElement.EnumerateArray())
        {
            if (r.GetProperty("draft").GetBoolean() || (!beta && r.GetProperty("prerelease").GetBoolean())) continue;
            var tag = r.GetProperty("tag_name").GetString()!;
            if (!IsUpgrade(tag,beta)) continue;
            string name = $"FirstChat-Desktop-Setup-{tag}-x64.exe";
            foreach (var asset in r.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != name || !asset.TryGetProperty("digest", out var property)) continue;
                string digest = property.GetString() ?? "";
                if (!Regex.IsMatch(digest, "^sha256:[a-f0-9]{64}$")) continue;
                long size = asset.GetProperty("size").GetInt64(); if (size is < 1 or > 500000000) continue;
                var page = $"https://github.com/{Repo}/releases";
                return new(tag, page + "/tag/" + tag, r.GetProperty("body").GetString() ?? "", new Uri($"{page}/download/{tag}/{name}"), digest[7..], size);
            }
        }
        return null;
    }
    public async Task<string> Download(IProgress<int> progress)
    {
        using var result = await web.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead); result.EnsureSuccessStatusCode();
        if (result.RequestMessage?.RequestUri?.Scheme != "https") throw new InvalidDataException();
        var path = Path.Combine(Paths.Root, Guid.NewGuid().ToString("N") + ".exe");
        await using var input = await result.Content.ReadAsStreamAsync();
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, true);
            var buffer = new byte[65536]; int read, last = -1;
            while ((read = await input.ReadAsync(buffer)) > 0)
            {
                if (output.Position + read > Size) throw new InvalidDataException();
                await output.WriteAsync(buffer.AsMemory(0, read));
                int pct = (int)(output.Position * 100 / Size); if (pct != last) progress.Report(last = pct);
            }
            if (output.Position != Size) throw new InvalidDataException();
            output.Position = 0;
            if (!Convert.ToHexString(await SHA256.HashDataAsync(output)).Equals(Digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            return path;
        }
        catch { File.Delete(path); throw; }
    }
}
