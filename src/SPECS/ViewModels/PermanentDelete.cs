using System.Windows;
using Specs.Core;
using Specs.Models;

namespace Specs.ViewModels;

/// <summary>Pregunta por lo que no entra en la Papelera. La respuesta por omisión es no borrar.</summary>
internal static class PermanentDelete
{
    private const int Listed = 12;

    public static bool Confirm(IReadOnlyList<(string Path, long Size)> items)
    {
        string list = string.Join("\n", items.Take(Listed).Select(i => $"• {i.Path}  ({Format.Bytes((ulong)i.Size)})"));
        if (items.Count > Listed) list += "\n" + L.F("… y {0} más", items.Count - Listed);
        return Msg.Show(L.F("{0} elemento(s) ({1}) no entran en la Papelera y se borrarían para siempre:\n\n{2}\n\n¿Borrarlos para siempre? No se van a poder recuperar.",
                items.Count, Format.Bytes((ulong)items.Sum(i => i.Size)), list),
            "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }
}
