using System.Globalization;
using System.Runtime.CompilerServices;

namespace ModManager.Tests.Text;

/// <summary>Every test reads Core's sentences in the neutral (English) table, whatever language the machine runs.
/// Only the UI culture is pinned: number and date formatting stay as they were for every existing test.</summary>
internal static class CultureTestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        // Formatting culture too: ICU is on in this project, so without this numbers and dates would follow the machine.
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }
}
