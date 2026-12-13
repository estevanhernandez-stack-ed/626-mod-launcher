using System.Globalization;
using System.Runtime.CompilerServices;

namespace ModManager.Tests.Text;

/// <summary>Every test reads Core's sentences in the neutral (English) table, whatever language the machine runs.
/// The formatting culture is pinned to invariant too, so number and date formatting match what every existing test
/// saw under InvariantGlobalization, which this project turns off to build named cultures.</summary>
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
