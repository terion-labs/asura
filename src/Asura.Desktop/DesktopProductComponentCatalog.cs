using Asura.App.ViewModels;
using Asura.Core.Vocabulary;

namespace Asura.Desktop;

internal sealed class DesktopProductComponentCatalog : IProductComponentCatalog
{
    public IReadOnlyList<ProductComponentViewModel> Components { get; } =
    [
        new("Avalonia Desktop", "12.0.5", ShellText.AboutComponentDesktopUi, "MIT"),
        new(
            "Chromium Embedded Framework",
            "150.0.9",
            ShellText.AboutComponentChromium,
            "BSD-3-Clause + bundled third-party notices"),
        new(
            "Exclr8CEF",
            "0.8.0-asura.11",
            ShellText.AboutComponentChromiumBinding,
            "MIT"),
        new(
            "Ghostty",
            "1.3.1",
            ShellText.AboutComponentTerminal,
            "MIT + GPL-3.0-or-later resources"),
        new(".NET", "10", ShellText.AboutComponentRuntime, "MIT + bundled notices"),
        new(
            "SQLite3 Multiple Ciphers",
            "2.4.0",
            ShellText.AboutComponentStorage,
            "MIT"),
        new("SSH.NET", "2026.0.0", ShellText.AboutComponentSsh, "MIT"),
        new("Fluent Icons", "2.1.333", ShellText.AboutComponentIcons, "MIT"),
    ];
}
