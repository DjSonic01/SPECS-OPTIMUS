using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Specs.Services;

/// <summary>
/// Objetos que comparten procesos de SPECS con y sin permisos de administrador (la ventana principal suele estar elevada y
/// el aviso del Programador de tareas no). Llevan permiso explícito para el usuario: si no, el primero que los crea
/// puede dejar afuera al otro.
/// </summary>
internal static class SharedSync
{
    private static SecurityIdentifier Me => WindowsIdentity.GetCurrent().User!;

    public static Mutex Mutex(string name)
    {
        var s = new MutexSecurity();
        s.AddAccessRule(new MutexAccessRule(Me, MutexRights.FullControl, AccessControlType.Allow));
        return MutexAcl.Create(false, name, out _, s);
    }

    public static EventWaitHandle Event(string name)
    {
        var s = new EventWaitHandleSecurity();
        s.AddAccessRule(new EventWaitHandleAccessRule(Me, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        return EventWaitHandleAcl.Create(false, EventResetMode.ManualReset, name, out _, s);
    }

    /// <summary>
    /// Carpeta nueva y con nombre al azar en %ProgramData%, creada ya con permisos solo para administradores y SYSTEM:
    /// nadie pudo haberla preparado antes. Para archivos que lee un proceso elevado; quien la pide la borra.
    /// </summary>
    public static string NewAdminFolder(string prefix = "SPECS-OPTIMUS-")
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), $"{prefix}{Guid.NewGuid():N}");
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var s = new DirectorySecurity();
        s.SetOwner(admins);
        s.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[] { admins, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            s.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(path).Create(s);
        return path;
    }
}
