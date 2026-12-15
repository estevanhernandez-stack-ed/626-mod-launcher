namespace ModManager.Tests.Globalization;

// Tests that set the process-wide default cultures. DisableParallelization keeps them from running while any other
// test reads a culture on a thread it never set, the same way the ManifestState collection guards SetRemote.
[CollectionDefinition("ProcessCulture", DisableParallelization = true)]
public sealed class ProcessCultureCollection;
