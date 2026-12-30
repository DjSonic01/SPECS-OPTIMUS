using System.Runtime.CompilerServices;

namespace Specs.Core
{
    // lo mínimo que pide Loc.cs
    public static class Log
    {
        public static string LogPath => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "specs-escenas", "specs.log");
        public static void Warn(string m) => Console.WriteLine("WARN " + m);
    }

    public sealed class AppSettings
    {
        public string Language { get; set; } = "";
        public long InstallerLanguageStamp { get; set; }
        public void Save() { }
        public static bool LoadFailed => false;
    }

    internal static class Idioma
    {
        /// <summary>ESCENAS_IDIOMA=en|pt dibuja los textos en ese idioma.</summary>
        [ModuleInitializer]
        internal static void Init() => L.Init(Environment.GetEnvironmentVariable("ESCENAS_IDIOMA") ?? "es");
    }
}
