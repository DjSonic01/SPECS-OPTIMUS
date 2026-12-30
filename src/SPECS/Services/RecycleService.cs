using System.IO;
using System.Runtime.InteropServices;
using Specs.Core;

namespace Specs.Services;

/// <summary>Resultado de enviar a la Papelera.</summary>
public sealed class RecycleResult
{
    public List<string> Moved { get; } = new();
    /// <summary>No entran en la Papelera: no se tocaron.</summary>
    public List<(string Path, long Size)> NoFit { get; } = new();
    public List<string> Failed { get; } = new();
    /// <summary>La Papelera no se pudo usar: no se borró nada.</summary>
    public bool Unavailable { get; set; }
}

/// <summary>
/// Envía archivos y carpetas a la Papelera con IFileOperation. Antes de cada borrado Windows avisa si el elemento
/// va a la Papelera; si no va, la operación se cancela y el elemento queda donde está. Nunca borra para siempre
/// salvo por <see cref="DeletePermanently"/>, que la pantalla llama solo después de preguntar.
/// </summary>
public static class RecycleService
{
    /// <summary>Capacidad de la Papelera (MB) y si no hay, para la unidad de una ruta. Se reemplaza en las pruebas.</summary>
    public static Func<string, (long? maxMb, bool noBin)> BinInfo = WindowsBinInfo;

    public static RecycleResult Recycle(IEnumerable<string> paths)
    {
        var result = new RecycleResult();
        var list = paths.ToList();
        // IFileOperation necesita un hilo STA propio
        var thread = new Thread(() =>
        {
            foreach (var p in list)
            {
                try { One(p, result); }
                catch (Exception ex) { result.Failed.Add(p); Log.Warn($"Recycle {p}: {ex.Message}"); }
            }
        }) { IsBackground = true };
        if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static bool Exists(string p) => File.Exists(p) || Directory.Exists(p);

    private static void One(string path, RecycleResult result)
    {
        if (!Path.IsPathFullyQualified(path) || !Exists(path)) { result.Failed.Add(path); return; }
        long size = SizeOf(path);
        var (maxMb, noBin) = BinInfo(path);
        if (!CleanRules.FitsRecycleBin(size, maxMb, noBin)) { result.NoFit.Add((path, size)); return; }
        if (result.Unavailable) { result.Failed.Add(path); return; }

        IFileOperation? op = null;
        IShellItem? item = null;
        var sink = new Sink();
        uint cookie = 0;
        try
        {
            try
            {
                op = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09"), true)!)!;
                Check(op.SetOperationFlags(FOF_SILENT | FOF_NOCONFIRMATION | FOF_ALLOWUNDO | FOF_NOERRORUI | FOF_WANTNUKEWARNING | FOFX_RECYCLEONDELETE | FOFX_EARLYFAILURE));
                Check(op.Advise(sink, out cookie));
            }
            catch (Exception ex)
            {
                result.Unavailable = true; result.Failed.Add(path);
                Log.Warn($"Papelera no disponible, no se borra nada: {ex.Message}");
                return;
            }
            var iid = typeof(IShellItem).GUID;
            Check(SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out item));
            Check(op.DeleteItem(item, IntPtr.Zero));
            int hr = op.PerformOperations();
            op.GetAnyOperationsAborted(out bool aborted);
            if (sink.Refused && Exists(path)) result.NoFit.Add((path, size));
            else if (hr >= 0 && !aborted && !Exists(path))
            {
                result.Moved.Add(path);
                if (!sink.Recycled) Log.Warn($"Recycle: Windows no confirmó que quedara en la Papelera: {path}");
            }
            else { result.Failed.Add(path); Log.Warn($"Recycle failed (0x{hr:X8}): {path}"); }
        }
        finally
        {
            if (op is not null)
            {
                if (cookie != 0) op.Unadvise(cookie);
                Marshal.FinalReleaseComObject(op);
            }
            if (item is not null) Marshal.FinalReleaseComObject(item);
        }
    }

    /// <summary>Borra sin pasar por la Papelera. Solo después de que el usuario lo confirmó.</summary>
    public static (List<string> deleted, List<string> failed) DeletePermanently(IEnumerable<string> paths)
    {
        var deleted = new List<string>();
        var failed = new List<string>();
        foreach (var p in paths)
        {
            try
            {
                // Directory.Delete no sigue uniones ni enlaces: borra el enlace, no su destino
                if (Directory.Exists(p)) Directory.Delete(p, recursive: true);
                else if (File.Exists(p)) File.Delete(p);
                else { failed.Add(p); continue; }
                deleted.Add(p);
                Log.Info($"Borrado definitivo (confirmado): {p}");
            }
            catch (Exception ex) { failed.Add(p); Log.Warn($"Delete {p}: {ex.Message}"); }
        }
        return (deleted, failed);
    }

    private static long SizeOf(string path)
    {
        try
        {
            if (File.Exists(path)) return new FileInfo(path).Length;
            return new DirectoryInfo(path).EnumerateFiles("*", new EnumerationOptions
            { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }).Sum(f => f.Length);
        }
        catch { return 0; }
    }

    // ---------- configuración de la Papelera ----------
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string mountPoint, [Out] char[] volumeName, uint length);

    private static (long?, bool) WindowsBinInfo(string path)
    {
        if (!OperatingSystem.IsWindows()) return (null, false);
        try
        {
            var root = Path.GetPathRoot(path) ?? "";
            if (root.StartsWith(@"\\")) return (null, true);                            // carpeta de red
            var type = new DriveInfo(root).DriveType;
            if (type is DriveType.Network or DriveType.Removable or DriveType.CDRom or DriveType.Ram) return (null, true);
            using (var policy = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"))
                if (policy?.GetValue("NoRecycleFiles") is int no && no == 1) return (null, true);
            var name = new char[64];
            long? guess = CleanRules.UnknownBinMb(new DriveInfo(root).TotalSize);      // sin dato de Windows, un límite prudente
            if (!GetVolumeNameForVolumeMountPoint(root, name, (uint)name.Length)) return (guess, false);
            var volume = new string(name).TrimEnd('\0');                                 // \\?\Volume{guid}\
            int open = volume.IndexOf('{'), close = volume.IndexOf('}');
            if (open < 0 || close < open) return (guess, false);
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + volume[open..(close + 1)]);
            if (k is null) return (guess, false);
            bool nuke = k.GetValue("NukeOnDelete") is int n && n == 1;
            long? max = k.GetValue("MaxCapacity") is int mb && mb >= 0 ? mb : guess;
            return (max, nuke);
        }
        catch (Exception ex) { Log.Warn($"Recycle bin settings: {ex.Message}"); return (0, false); }   // no se sabe nada: se pregunta
    }

    // ---------- COM ----------
    private const uint FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400,
        FOF_WANTNUKEWARNING = 0x4000,   // última defensa: si algo se fuera a borrar para siempre, Windows pregunta
        FOFX_RECYCLEONDELETE = 0x00080000, FOFX_EARLYFAILURE = 0x00100000, TSF_DELETE_RECYCLE_IF_POSSIBLE = 0x80;
    private const int E_ABORT = unchecked((int)0x80004004);

    private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid iid, out IShellItem item);

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem { }

    // El orden de los métodos es el de la interfaz de Windows: no se puede cambiar.
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        [PreserveSig] int Advise(IFileOperationProgressSink sink, out uint cookie);
        [PreserveSig] int Unadvise(uint cookie);
        [PreserveSig] int SetOperationFlags(uint flags);
        [PreserveSig] int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
        [PreserveSig] int SetProgressDialog(IntPtr dialog);
        [PreserveSig] int SetProperties(IntPtr properties);
        [PreserveSig] int SetOwnerWindow(IntPtr window);
        [PreserveSig] int ApplyPropertiesToItem(IShellItem item);
        [PreserveSig] int ApplyPropertiesToItems(IntPtr items);
        [PreserveSig] int RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
        [PreserveSig] int RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string name);
        [PreserveSig] int MoveItem(IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
        [PreserveSig] int MoveItems(IntPtr items, IShellItem folder);
        [PreserveSig] int CopyItem(IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
        [PreserveSig] int CopyItems(IntPtr items, IShellItem folder);
        [PreserveSig] int DeleteItem(IShellItem item, IntPtr sink);
        [PreserveSig] int DeleteItems(IntPtr items);
        [PreserveSig] int NewItem(IShellItem folder, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string template, IntPtr sink);
        [PreserveSig] int PerformOperations();
        [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }

    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperationProgressSink
    {
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int result);
        [PreserveSig] int PreRenameItem(uint flags, IntPtr item, IntPtr name);
        [PreserveSig] int PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr created);
        [PreserveSig] int PreMoveItem(uint flags, IntPtr item, IntPtr folder, IntPtr name);
        [PreserveSig] int PostMoveItem(uint flags, IntPtr item, IntPtr folder, IntPtr name, int result, IntPtr created);
        [PreserveSig] int PreCopyItem(uint flags, IntPtr item, IntPtr folder, IntPtr name);
        [PreserveSig] int PostCopyItem(uint flags, IntPtr item, IntPtr folder, IntPtr name, int result, IntPtr created);
        [PreserveSig] int PreDeleteItem(uint flags, IntPtr item);
        [PreserveSig] int PostDeleteItem(uint flags, IntPtr item, int result, IntPtr created);
        [PreserveSig] int PreNewItem(uint flags, IntPtr folder, IntPtr name);
        [PreserveSig] int PostNewItem(uint flags, IntPtr folder, IntPtr name, IntPtr template, uint attributes, int result, IntPtr created);
        [PreserveSig] int UpdateProgress(uint total, uint soFar);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }

    private sealed class Sink : IFileOperationProgressSink
    {
        /// <summary>Se canceló porque el elemento se habría borrado para siempre.</summary>
        public bool Refused { get; private set; }
        /// <summary>Windows devolvió el elemento creado en la Papelera.</summary>
        public bool Recycled { get; private set; }

        public int PreDeleteItem(uint flags, IntPtr item)
        {
            if ((flags & TSF_DELETE_RECYCLE_IF_POSSIBLE) != 0) return 0;
            Refused = true;
            return E_ABORT;
        }
        public int PostDeleteItem(uint flags, IntPtr item, int result, IntPtr created)
        {
            if (result >= 0 && created != IntPtr.Zero) Recycled = true;
            return 0;
        }

        public int StartOperations() => 0;
        public int FinishOperations(int result) => 0;
        public int PreRenameItem(uint flags, IntPtr item, IntPtr name) => 0;
        public int PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr created) => 0;
        public int PreMoveItem(uint flags, IntPtr item, IntPtr folder, IntPtr name) => 0;
        public int PostMoveItem(uint flags, IntPtr item, IntPtr folder, IntPtr name, int result, IntPtr created) => 0;
        public int PreCopyItem(uint flags, IntPtr item, IntPtr folder, IntPtr name) => 0;
        public int PostCopyItem(uint flags, IntPtr item, IntPtr folder, IntPtr name, int result, IntPtr created) => 0;
        public int PreNewItem(uint flags, IntPtr folder, IntPtr name) => 0;
        public int PostNewItem(uint flags, IntPtr folder, IntPtr name, IntPtr template, uint attributes, int result, IntPtr created) => 0;
        public int UpdateProgress(uint total, uint soFar) => 0;
        public int ResetTimer() => 0;
        public int PauseTimer() => 0;
        public int ResumeTimer() => 0;
    }
}
