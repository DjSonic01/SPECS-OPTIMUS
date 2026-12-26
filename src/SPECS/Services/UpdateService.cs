using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using Specs.Core;

namespace Specs.Services;

/// <summary>
/// Aviso de versión nueva: consulta la última versión publicada en GitHub («Releases») del repositorio que
/// configure el usuario. Sin repositorio configurado no hace ninguna conexión.
/// </summary>
public static class UpdateService
{
    public sealed record Release(Version Version, string Tag, string Name, string Url);

    public static Version Current => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    public static bool IsConfigured => System.Text.RegularExpressions.Regex.IsMatch(AppSettings.Current.UpdateRepo.Trim(), @"^[\w.-]+/[\w.-]+$");

    /// <summary>Devuelve la versión publicada si es más nueva, null si no hay ninguna más nueva; lanza si falla la consulta.</summary>
    public static async Task<Release?> CheckAsync(CancellationToken ct = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("Escribí el repositorio de GitHub donde publicás las versiones (usuario/repositorio).");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"SPECS-OPTIMUS/{Current}");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var json = await http.GetStringAsync($"https://api.github.com/repos/{AppSettings.Current.UpdateRepo.Trim()}/releases/latest", ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        string name = root.TryGetProperty("name", out var n) ? n.GetString() ?? tag : tag;
        string url = root.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "";
        AppSettings.Current.UpdateLastCheck = DateTime.Now;
        AppSettings.Current.Save();
        var m = System.Text.RegularExpressions.Regex.Match(tag, @"\d+(\.\d+){0,3}");
        if (!m.Success || !Version.TryParse(m.Value.Contains('.') ? m.Value : m.Value + ".0", out var v)) return null;
        var cur = Current;
        return Normalize(v) > Normalize(new Version(cur.Major, cur.Minor, Math.Max(0, cur.Build))) ? new Release(v, tag, name, url) : null;
    }

    private static Version Normalize(Version v) => new(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build));

    /// <summary>Comprobación automática: una vez por día, en segundo plano.</summary>
    public static async Task AutoCheckAsync()
    {
        var s = AppSettings.Current;
        if (!s.UpdateAuto || !IsConfigured || DateTime.Now - s.UpdateLastCheck < TimeSpan.FromDays(1)) return;
        try
        {
            var r = await CheckAsync();
            if (r is not null)
                App.Tray?.Notify("Hay una versión nueva de SPECS OPTIMUS", L.F("{0} está disponible. Abrí Configuración → Actualizaciones para descargarla.", r.Name));
        }
        catch (Exception ex) { Log.Warn($"Update check: {ex.Message}"); }
    }
}
