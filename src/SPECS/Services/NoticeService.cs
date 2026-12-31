using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Specs.Core;

namespace Specs.Services;

/// <summary>Un aviso en la lista de la campana.</summary>
public sealed class NoticeItem : ObservableObject
{
    public NoticeItem(Notice data, Action? action) { Data = data; Action = action; }
    public Notice Data { get; }
    /// <summary>Solo mientras el programa sigue abierto: no se guarda.</summary>
    public Action? Action { get; }
    public string Title => Data.Title;
    public string Text => Data.Text;
    public string Time => Data.When.Date == DateTime.Today ? Data.When.ToString("HH:mm") : Data.When.ToString("g", L.Culture);
    public bool IsUnread => !Data.Read;
    public string Glyph => Data.Kind switch { NoticeKind.Warning => "\uE7BA", NoticeKind.Update => "\uE896", _ => "\uE946" };
    public string Spoken => (IsUnread ? L.T("Sin leer") + ". " : "") + $"{Time}. {Title}. {Text}";
    public void Refresh() { OnPropertyChanged(nameof(IsUnread)); OnPropertyChanged(nameof(Spoken)); OnPropertyChanged(nameof(Time)); }
}

/// <summary>
/// Todos los avisos pasan por acá: se guardan para la campana y se muestran con el globo de la bandeja o,
/// si no hay ícono, con una ventana propia.
/// </summary>
public sealed class NoticeService : ObservableObject
{
    public static NoticeService Instance { get; } = new();

    private readonly List<Notice> _list;

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPECS", "avisos.json");

    private NoticeService()
    {
        _list = Load();
        foreach (var n in _list) Items.Add(new NoticeItem(n, null));
    }

    public ObservableCollection<NoticeItem> Items { get; } = new();
    public int Unread => _list.Count(n => !n.Read);
    public bool HasUnread => Unread > 0;
    public bool IsEmpty => _list.Count == 0;
    public string Badge => Unread > 9 ? "9+" : Unread.ToString();
    public string BellName => Unread == 0 ? L.T("Avisos") : L.F("Avisos ({0} sin leer)", Unread);

    /// <summary>Título y texto en español (se traducen acá) o ya traducidos.</summary>
    /// <param name="quiet">Solo queda en la campana: sin globo ni ventana.</param>
    public void Post(string title, string text, NoticeKind kind = NoticeKind.Info, Action? action = null, bool quiet = false)
    {
        var app = Application.Current;
        if (app is null) return;
        if (!app.Dispatcher.CheckAccess()) { app.Dispatcher.BeginInvoke(() => Post(title, text, kind, action, quiet)); return; }
        var notice = new Notice { When = DateTime.Now, Title = L.T(title), Text = L.T(text), Kind = kind };
        NoticeRules.Add(_list, notice);
        var item = new NoticeItem(notice, action);
        Items.Insert(0, item);
        while (Items.Count > NoticeRules.Max) Items.RemoveAt(Items.Count - 1);
        Changed();
        if (!quiet) Show(item);
    }

    /// <summary>Vuelve a mostrar un aviso que ya está en la campana, sin anotarlo otra vez.</summary>
    public void Toast(string title, string text, NoticeKind kind, Action action)
        => Show(new NoticeItem(new Notice { When = DateTime.Now, Title = L.T(title), Text = L.T(text), Kind = kind }, action));

    private static void Show(NoticeItem item)
    {
        try
        {
            if (App.Tray is { HasIcon: true } tray) tray.Balloon(item.Title, item.Text, item.Action);
            else if (!Views.NoticeWindow.GameInFullScreen()) Views.NoticeWindow.Present(item);
        }
        catch (Exception ex) { Log.Warn($"Notice: {ex.Message}"); }
    }

    /// <summary>Marca el aviso como leído y hace su acción, si todavía tiene sentido.</summary>
    public void Open(NoticeItem item)
    {
        if (!item.Data.Read) { item.Data.Read = true; item.Refresh(); Changed(); }
        try
        {
            if (item.Data.Kind == NoticeKind.Update)
            {
                // Vale también para un aviso de una vez anterior; si ya se actualizó, no abre nada.
                if (UpdateService.Instance.HasNotice) Views.UpdateWindow.Open();
            }
            else item.Action?.Invoke();
        }
        catch (Exception ex) { Log.Warn($"Notice action: {ex.Message}"); }
    }

    public void MarkAllRead()
    {
        foreach (var item in Items.Where(i => i.IsUnread)) { item.Data.Read = true; item.Refresh(); }
        Changed();
    }

    public void Clear()
    {
        _list.Clear();
        Items.Clear();
        Changed();
    }

    private void Changed()
    {
        foreach (var name in new[] { nameof(Unread), nameof(HasUnread), nameof(IsEmpty), nameof(Badge), nameof(BellName) })
            OnPropertyChanged(name);
        Save();
    }

    private static List<Notice> Load()
    {
        try
        {
            var f = new FileInfo(FilePath);
            if (f.Exists && f.Length < 1_000_000)
            {
                var json = File.ReadAllText(f.FullName);
                var list = NoticeRules.Read(json);
                if (list.Count == 0 && json.Trim() is not ("" or "[]")) Log.Warn("Notices load: archivo dañado, se empieza de cero");
                return list;
            }
        }
        catch (Exception ex) { Log.Warn($"Notices load: {ex.Message}"); }
        return new();
    }

    private void Save()
    {
        if (AppSettings.ReadOnly) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath + ".tmp", NoticeRules.Write(_list));
            File.Move(FilePath + ".tmp", FilePath, overwrite: true);
        }
        catch (Exception ex) { Log.Warn($"Notices save: {ex.Message}"); }
    }
}
