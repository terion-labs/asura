using Asura.Application.Localization;
using Asura.ConnectionBackend;

namespace Asura.Backend;

/// <summary>An owned, UI-free operation process; stdin/stdout are private binary IPC.</summary>
internal static class Program
{
    private static Task<int> Main(string[] args)
    {
        // Before anything reads text: the readable failures and labels this
        // process sends back are in the language the app runs in.
        ProcessLocale.ApplyHandedDown();
        return args.Length == 2
            ? ConnectionBackendCommand.RunAsync(args[0], args[1]) : Task.FromResult(64);
    }
}
