using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Lo que trae un archivo de preferencias, ya validado.</summary>
public sealed class PreferencesPackage
{
    public string Version { get; init; } = "?";
    /// <summary>Solo propiedades de la lista blanca, con su tipo y dentro de rango.</summary>
    public Dictionary<string, object?> Values { get; init; } = new();
    /// <summary>Valores que venían y no se aceptaron.</summary>
    public int Ignored { get; init; }
    public byte[]? Image { get; init; }
    public string ImageExtension { get; init; } = "";
}

/// <summary>
/// Qué preferencias viajan de una PC a otra y cómo se lee un archivo que puede venir de cualquiera:
/// solo lo que está en la lista, con tamaños limitados y sin nada que ejecute, abra o cierre algo.
/// </summary>
public static partial class PreferencesPortability
{
    public const int MaxFileBytes = 20 * 1024 * 1024, MaxJsonBytes = 1024 * 1024, MaxImageBytes = 20 * 1024 * 1024;
    private const string JsonName = "preferencias.json", VersionName = "version.txt";
    private const int MaxExtraWidgets = 8, MaxList = 60;
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp" };

    private static readonly (double Min, double Max) Percent = (50, 250), Position = (-32000, 32000);

    /// <summary>Límites de cada número que viaja.</summary>
    private static readonly Dictionary<string, (double Min, double Max)> Ranges = new(StringComparer.Ordinal)
    {
        ["AlertCpuTempLimit"] = (50, 110), ["AlertGpuTempLimit"] = (50, 110), ["AlertLowSpacePercent"] = (2, 30),
        ["CustomCorner"] = (0, 24), ["CustomImageOpacity"] = (0.05, 1), ["InterfaceOpacity"] = (0.3, 1),
        ["WidgetOpacity"] = (0, 1), ["WidgetCorner"] = (0, 40), ["WidgetScale"] = (0.5, 3), ["WidgetExtraSize"] = (6, 40),
        ["WidgetValueSize"] = Percent, ["WidgetLabelSize"] = Percent, ["WidgetLeft"] = Position, ["WidgetTop"] = Position,
        ["FpsScale"] = (0.5, 3), ["FpsFontSize"] = (8, 96), ["FpsTextOpacity"] = (0, 1), ["FpsBgOpacity"] = (0, 1),
    };

    /// <summary>Lo que viaja: apariencia, tema propio, fuentes, widgets, FPS, alertas, atajos, idioma, inicio y limpieza elegida.</summary>
    public static readonly string[] Allowed =
    {
        "Theme", "Accent", "CompactNav", "DashboardShowCores", "DashboardShowGpuZones", "ShowIntegratedGpu",
        "InterfaceOpacity", "UiFontOverride", "HeadFontOverride", "AnimateSkins",
        "CustomBg", "CustomPanel", "CustomCard", "CustomLine", "CustomText", "CustomTextDim", "CustomAccent", "CustomCorner", "CustomImageOpacity",
        "Language", "StartPage",
        "ExtraWidgets", "WidgetEnabled", "WidgetTopmost", "WidgetMode", "WidgetLocked", "WidgetOpacity", "WidgetCorner", "WidgetStyle",
        "WidgetScale", "WidgetRestore", "WidgetOrder", "WidgetDiskSort", "WidgetFont", "WidgetLabelFont", "WidgetExtraFont", "WidgetExtraSize",
        "WidgetTextColor", "WidgetContrast", "WidgetColors", "WidgetShowIcon", "WidgetShowName", "WidgetShowSignature", "WidgetExtra",
        "WidgetLeft", "WidgetTop", "WidgetItems", "WidgetValueSize", "WidgetLabelSize", "WidgetItemSizes", "WidgetCoreMode", "WidgetGpuMode",
        "FpsEnabled", "FpsCorner", "FpsScale", "FpsFont", "FpsFontSize", "FpsColor", "FpsTextOpacity", "FpsBgOpacity", "FpsShowFrameTime",
        "FpsShowLow", "FpsShowProcess", "FpsHotkey", "FpsShowCpu", "FpsShowGpu", "FpsShowRam", "FpsRecordSessions", "FpsBackground",
        "AlertsEnabled", "AlertCpuTemp", "AlertCpuTempLimit", "AlertGpuTemp", "AlertGpuTempLimit", "AlertDiskHealth", "AlertLowSpace", "AlertLowSpacePercent",
        "Hotkeys",
        "CleanScheduleTargets",
        "MonthlyNotice", "DashboardOrder", "DashboardHidden",
        "FavoriteSkins", "SkinSchedule", "SkinDay", "SkinDayAt", "SkinNight", "SkinNightAt", "Profiles",
        "NavFolding", "NavFolded",
    };

    /// <summary>
    /// Lo que nunca viaja: es de este equipo o haría que el programa actúe (cerrar o abrir programas, planes de energía,
    /// limpiezas, actualizaciones, inicio con Windows), además de fechas, rutas y marcas de discos.
    /// </summary>
    public static readonly string[] Excluded =
    {
        "LiveIntervalSeconds", "StartMinimized", "TrayIcon", "MinimizeToTray", "CloseToTray", "InstallerLanguageStamp",
        "DiskHealthSeen", "DiskHealthChecked", "DiskHealthMarks",
        "GameModeEnabled", "GameModePower", "GameModeRam", "GameModeCloseApps", "GameModeApps", "GameModeForceClose", "GameModeNotify",
        "GameModePrevScheme", "GameModePrevOverlay",
        "CleanScheduleEnabled", "CleanScheduleFreq", "CleanScheduleLast", "CleanScheduleSummary",
        "FinderFolder", "FinderMinMb",
        "UpdateModeName", "UpdateAuto", "UpdateLastCheck", "UpdateSeen", "UpdateSkipped", "UpdateRemindFrom", "UpdatePending",
        "UpdateAutoWaitUntil", "UpdateFailed", "UpdateReopenHidden",
        "CustomImage",   // es una ruta: la imagen viaja como archivo aparte
        "MonSensors", "MonNetwork", "MonDiskActivity", "SpeedTestShort", "SpeedPlanDown", "SpeedPlanUp",
        "RamWorkingSets", "RamSystemCache", "RamStandbyLow", "RamStandby", "RamModified", "RamCombine", "RamAutoEnabled",
        "RamAutoThreshold", "RamAutoIntervalMin", "StorageSort",
        "ReportHidePersonal", "ReportFormat", "HistoryEnabled", "MonthlyNoticeLast",
        "ActiveProfile", "ProfileBackup",   // lo que está puesto ahora en este equipo
        "UpdateBellVersion", "WelcomeDone",
    };

    /// <summary>Atajos que se aceptan de un archivo: ninguno borra, libera memoria ni toca apagados.</summary>
    private static readonly string[] SafeHotkeys = { "fps", "widget", "gamemode", "open" };

    // Texto corto sin barras, dos puntos ni «#»: nunca puede ser una ruta ni una dirección.
    [GeneratedRegex(@"^[\p{L}\p{N} ·_()+.,%°→'’-]{0,60}$")] private static partial Regex SafeText();
    [GeneratedRegex(@"^[\p{L}\p{N} ]{0,40}$")] private static partial Regex FontName();
    [GeneratedRegex(@"^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")] private static partial Regex Color();
    // Siempre con Ctrl, Alt o Win: un archivo ajeno no puede dejar una acción en una tecla suelta.
    [GeneratedRegex(@"^(?=.*(Ctrl|Alt|Win)\+)((Ctrl|Alt|Shift|Win)\+){1,4}[A-Za-z0-9]{1,12}$")] private static partial Regex Combo();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    // ------------------------------------------------------------ escribir

    public static string ToJson(AppSettings s)
    {
        var data = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var name in Allowed)
            data[name] = typeof(AppSettings).GetProperty(name)!.GetValue(s);
        data["Hotkeys"] = s.Hotkeys.Where(h => SafeHotkeys.Contains(h.Key)).ToDictionary(h => h.Key, h => h.Value);
        data["Profiles"] = ProfileRules.Portable(s.Profiles);
        return JsonSerializer.Serialize(data, Options);
    }

    public static void Write(Stream target, AppSettings s, string version, byte[]? image, string imageExtension)
    {
        using var zip = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        void Entry(string name, byte[] data)
        {
            using var w = zip.CreateEntry(name).Open();
            w.Write(data);
        }
        Entry(JsonName, Encoding.UTF8.GetBytes(ToJson(s)));
        Entry(VersionName, Encoding.UTF8.GetBytes(version));
        var ext = imageExtension.ToLowerInvariant();
        if (image is not null && image.Length <= MaxImageBytes && IsImage(image, ext)) Entry("fondo" + ext, image);
    }

    // ------------------------------------------------------------ leer

    /// <summary>Lee y valida. Cualquier cosa fuera de lo esperado lanza <see cref="InvalidDataException"/>.</summary>
    public static PreferencesPackage Read(byte[] file)
    {
        if (file.Length > MaxFileBytes) throw new InvalidDataException("Archivo demasiado grande.");
        try
        {
            using var zip = new ZipArchive(new MemoryStream(file, writable: false), ZipArchiveMode.Read);
            if (zip.Entries.Count > 3) throw new InvalidDataException("Archivos de más.");
            byte[]? json = null, version = null, image = null;
            string ext = "";
            foreach (var e in zip.Entries)
            {
                // Solo los nombres esperados, tal cual: sin carpetas, sin rutas y sin repetir.
                if (e.FullName == JsonName && json is null) json = Bytes(e, MaxJsonBytes);
                else if (e.FullName == VersionName && version is null) version = Bytes(e, 100);
                else if (image is null && ImageExtensions.Contains(ext = e.FullName.StartsWith("fondo.", StringComparison.Ordinal) ? e.FullName[5..] : ""))
                {
                    image = Bytes(e, MaxImageBytes);
                    if (!IsImage(image, ext)) throw new InvalidDataException("La imagen no es válida.");
                }
                else throw new InvalidDataException("Archivo inesperado.");
            }
            if (json is null) throw new InvalidDataException("Faltan las preferencias.");
            var (values, ignored) = Parse(json);
            var v = version is null ? "" : Encoding.UTF8.GetString(version).Trim();
            return new PreferencesPackage
            {
                Version = Regex.IsMatch(v, @"^\d{1,4}(\.\d{1,4}){0,3}$") ? v : "?",
                Values = values, Ignored = ignored, Image = image, ImageExtension = image is null ? "" : ext,
            };
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("No es una copia de preferencias.", ex);
        }
    }

    /// <summary>Se lee hasta el límite: el tamaño que declara el zip no se da por cierto.</summary>
    private static byte[] Bytes(ZipArchiveEntry e, int max)
    {
        using var source = e.Open();
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int n;
        while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (copy.Length + n > max) throw new InvalidDataException("Archivo demasiado grande.");
            copy.Write(buffer, 0, n);
        }
        return copy.ToArray();
    }

    /// <summary>El contenido es del formato que dice la extensión.</summary>
    public static bool IsImage(byte[] d, string extension)
    {
        static bool Starts(byte[] d, int at, params byte[] magic) => d.Length >= at + magic.Length && d.AsSpan(at, magic.Length).SequenceEqual(magic);
        return extension.ToLowerInvariant() switch
        {
            ".png" => Starts(d, 0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            ".jpg" or ".jpeg" => Starts(d, 0, 0xFF, 0xD8, 0xFF),
            ".gif" => Starts(d, 0, (byte)'G', (byte)'I', (byte)'F', (byte)'8'),
            ".bmp" => Starts(d, 0, (byte)'B', (byte)'M') && d.Length > 30 && BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(14)) >= 12,
            ".webp" => Starts(d, 0, (byte)'R', (byte)'I', (byte)'F', (byte)'F') && Starts(d, 8, (byte)'W', (byte)'E', (byte)'B', (byte)'P'),
            _ => false,
        };
    }

    public static (Dictionary<string, object?> Values, int Ignored) Parse(byte[] json)
    {
        try
        {
            ReadOnlyMemory<byte> data = json.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? json.AsMemory(3) : json;
            using var doc = JsonDocument.Parse(data, new JsonDocumentOptions { MaxDepth = 8 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("No son preferencias.");
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            int ignored = 0;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (Allowed.Contains(p.Name) && typeof(AppSettings).GetProperty(p.Name) is { } prop
                    && TryValue(prop, p.Value, out var v, ref ignored))
                    values[p.Name] = v;
                else ignored++;
            }
            if (values.Count == 0) throw new InvalidDataException("No trae preferencias.");
            return (values, ignored);
        }
        catch (JsonException ex) { throw new InvalidDataException("El archivo de preferencias está dañado.", ex); }
    }

    private static bool TryValue(PropertyInfo prop, JsonElement e, out object? value, ref int ignored)
    {
        var name = prop.Name;
        var type = prop.PropertyType;
        value = null;
        if (type == typeof(bool?) && e.ValueKind == JsonValueKind.Null) return true;
        if (type == typeof(bool) || type == typeof(bool?))
        {
            if (e.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
            value = e.GetBoolean();
            return true;
        }
        if (type == typeof(double))
        {
            if (!Ranges.TryGetValue(name, out var range)) return false;
            // la posición sin definir del widget se guarda como «NaN»
            if (range == Position && e.ValueKind == JsonValueKind.String && e.GetString() == "NaN") { value = double.NaN; return true; }
            if (e.ValueKind != JsonValueKind.Number || !e.TryGetDouble(out var d) || !double.IsFinite(d)) return false;
            value = Math.Clamp(d, range.Min, range.Max);
            return true;
        }
        if (type == typeof(string))
        {
            if (e.ValueKind != JsonValueKind.String || e.GetString() is not { } s) return false;
            bool ok = name.StartsWith("Custom", StringComparison.Ordinal) ? Color().IsMatch(s)
                    : name == "Language" ? s is "" or "es" or "en" or "pt"
                    : name.Contains("Font", StringComparison.Ordinal) ? FontName().IsMatch(s)
                    : name is "SkinDay" or "SkinNight" ? SafeText().IsMatch(s) && SkinRules.IsKnownTheme(s)
                    : name is "SkinDayAt" or "SkinNightAt" ? SkinScheduleRules.TryTime(s, out _)
                    : SafeText().IsMatch(s);
            if (ok) value = s;
            return ok;
        }
        if (type == typeof(List<string>))
        {
            if (e.ValueKind != JsonValueKind.Array || e.GetArrayLength() > MaxList) return false;
            var list = new List<string>();
            foreach (var x in e.EnumerateArray())
                if (x.ValueKind == JsonValueKind.String && SafeText().IsMatch(x.GetString()!)
                    && (name != "FavoriteSkins" || SkinRules.IsKnownTheme(x.GetString()!))) list.Add(x.GetString()!);
                else ignored++;
            // el Panel solo conoce sus propios bloques
            if (name.StartsWith("Dashboard", StringComparison.Ordinal)) ignored += list.RemoveAll(x => !DashboardRules.Blocks.Contains(x));
            value = name == "NavFolded" ? NavRules.Clean(list) : list.Distinct().ToList();
            return true;
        }
        if (type == typeof(Dictionary<string, string>) || type == typeof(Dictionary<string, double>))
        {
            if (e.ValueKind != JsonValueKind.Object) return false;
            bool hotkeys = name == "Hotkeys";
            var texts = new Dictionary<string, string>();
            var numbers = new Dictionary<string, double>();
            foreach (var p in e.EnumerateObject())
            {
                if (texts.Count + numbers.Count >= MaxList) { ignored++; continue; }
                if (!SafeText().IsMatch(p.Name) || (hotkeys && !SafeHotkeys.Contains(p.Name))) ignored++;
                else if (type == typeof(Dictionary<string, double>))
                {
                    if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDouble(out var d) && double.IsFinite(d)) numbers[p.Name] = Math.Clamp(d, Percent.Min, Percent.Max);
                    else ignored++;
                }
                else if (p.Value.ValueKind == JsonValueKind.String && p.Value.GetString() is { } s
                         && (hotkeys ? s.Length == 0 || Combo().IsMatch(s) : SafeText().IsMatch(s))) texts[p.Name] = s;
                else ignored++;
            }
            value = type == typeof(Dictionary<string, double>) ? numbers : texts;
            return true;
        }
        if (type == typeof(List<Profile>))
        {
            if (e.ValueKind != JsonValueKind.Array || e.GetArrayLength() > MaxList) return false;
            var list = new List<Profile>();
            foreach (var x in e.EnumerateArray())
            {
                if (x.ValueKind != JsonValueKind.Object || list.Count >= ProfileRules.MaxUser + 3) { ignored++; continue; }
                var profile = new Profile();
                foreach (var p in x.EnumerateObject())
                {
                    // los disparadores y la energía no se leen de un archivo
                    if (p.Name is "OnSchedule" or "OnGame" or "Days" or "From" or "To" or "Power") continue;
                    var v = p.Value;
                    string? text = v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                    bool? flag = v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
                    bool safe = text is not null && SafeText().IsMatch(text);
                    bool nothing = v.ValueKind == JsonValueKind.Null;
                    if (p.Name == "Id" && safe) profile.Id = text!;
                    else if (p.Name == "Name" && safe) profile.Name = text!;
                    else if (p.Name == "Theme" && safe && (text!.Length == 0 || SkinRules.IsKnownTheme(text))) profile.Theme = text!;
                    else if (p.Name == "Accent" && safe) profile.Accent = text!;
                    else if (p.Name == "Animate" && (flag is not null || nothing)) profile.Animate = flag;
                    else if (p.Name == "Widgets" && (flag is not null || nothing)) profile.Widgets = flag;
                    else if (p.Name == "Fps" && (flag is not null || nothing)) profile.Fps = flag;
                    else if (p.Name == "Alerts" && (flag is not null || nothing)) profile.Alerts = flag;
                    else ignored++;
                }
                list.Add(profile);
            }
            value = list;
            return true;
        }
        if (type == typeof(List<WidgetConfig>))
        {
            if (e.ValueKind != JsonValueKind.Array) return false;
            var list = new List<WidgetConfig>();
            foreach (var x in e.EnumerateArray())
            {
                if (x.ValueKind != JsonValueKind.Object || list.Count >= MaxExtraWidgets) { ignored++; continue; }
                var w = new WidgetConfig();
                foreach (var p in x.EnumerateObject())
                    if (typeof(WidgetConfig).GetProperty(p.Name) is { } wp && TryValue(wp, p.Value, out var v, ref ignored)) wp.SetValue(w, v);
                    else ignored++;
                list.Add(w);
            }
            value = list;
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------ aplicar

    /// <summary>Pone los valores validados sobre las preferencias actuales; lo demás queda como está.</summary>
    /// <param name="exact">Se vuelve a una copia anterior: los perfiles quedan como estaban en ella.</param>
    public static void Apply(AppSettings s, PreferencesPackage package, bool exact = false)
    {
        foreach (var (name, value) in package.Values)
        {
            if (name == "Hotkeys")
            {
                foreach (var (id, combo) in (Dictionary<string, string>)value!) s.Hotkeys[id] = combo;
                continue;
            }
            // Con la limpieza programada encendida, un archivo no puede cambiar qué se borra.
            if (name == "CleanScheduleTargets" && s.CleanScheduleEnabled) continue;
            if (name == "Profiles")
            {
                var profiles = (List<Profile>)value!;
                if (profiles.Count > 0 || exact) s.Profiles = ProfileRules.Merge(s.Profiles, profiles, exact);
                continue;
            }
            typeof(AppSettings).GetProperty(name)!.SetValue(s, value);
        }
    }

    /// <summary>Un widget guardado en otra pantalla se trae adentro de la principal (la primera de la lista).</summary>
    public static (double Left, double Top) Inside(double left, double top, IReadOnlyList<(double X, double Y, double Width, double Height)> screens)
    {
        if (double.IsNaN(left) || double.IsNaN(top) || screens.Count == 0) return (left, top);
        // alcanza con que se vea la parte de arriba a la izquierda, para poder agarrarlo
        if (screens.Any(r => left >= r.X - 20 && left <= r.X + r.Width - 80 && top >= r.Y - 10 && top <= r.Y + r.Height - 60)) return (left, top);
        var p = screens[0];
        return (Math.Clamp(left, p.X, Math.Max(p.X, p.X + p.Width - 320)), Math.Clamp(top, p.Y, Math.Max(p.Y, p.Y + p.Height - 240)));
    }
}
