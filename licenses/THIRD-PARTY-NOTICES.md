# Asura third-party notices

This file records the managed packages included in the Asura desktop
publish and indexes the runtime notices currently bundled with the application.
Package authors retain all rights granted by their respective licenses.
Asura does not claim ownership of these components.

## Asura licensing and source

Copyright (c) 2026 Terion Labs and contributors. Unless separately identified,
Asura is free software under the GNU Affero General Public License, version 3
only (AGPL-3.0-only). You may redistribute and modify it under those terms.
It comes without warranty, including merchantability or fitness for a particular
purpose. See ASURA-LICENSE.txt (LICENSE in the repository) for the full text.

Find the corresponding source, build scripts and networking sources for an
official build at https://github.com/terion-labs/asura/releases under the
matching vVERSION tag. The desktop Help menu opens Release Notes. Distributors
of modified builds must provide their own corresponding source as applicable.

### Additional permission under GNU AGPL version 3, section 7

For Asura code they have authority to license, Terion Labs and contributors
grant permission to link or combine that code with the following unmodified
packages, individually or together, and to convey the resulting work:

- Oracle.ManagedDataAccess.Core 23.7.0 (Oracle Free Distribution, Hosting, and Use Terms and Conditions)
- Oracle.ManagedDataAccess.Core 23.26.401 (Oracle Free Distribution, Hosting, and Use Terms and Conditions)
- Microsoft.Data.SqlClient.SNI.runtime 6.0.2 (Microsoft Software License Terms for the SNI library)
- Microsoft.Data.SqlClient.SNI.runtime 6.0.3 (Microsoft Software License Terms for the SNI library)
- FirebirdSql.Data.FirebirdClient 10.3.1 (Initial Developer's Public License 1.0)
- FirebirdSql.Data.FirebirdClient 10.3.4 (Initial Developer's Public License 1.0)
- Svg.Custom 5.1.1 (Microsoft Public License)
- Svg.Custom 5.2.5 (Microsoft Public License)

These packages may remain under their own terms. The Corresponding Source
for the combination may omit the source of those packages to the extent
their own licenses permit. All other AGPL obligations continue to apply,
including for Asura's adapter code and build scripts. This permission grants
no rights in third-party code. Comply with each package's own terms and
retain required notices. You may remove this permission as provided in
section 7. A contributor may extend it to their changes.

FirebirdSql.Data.FirebirdClient (c) 2002–2025, [source for 10.3.1](https://github.com/FirebirdSQL/NETProvider/tree/a5356c6ae84e9da00e773bb2cd0e68ccfcfb0e7b) and [source for 10.3.4](https://github.com/FirebirdSQL/NETProvider/tree/c6ad75a7f72bb32e1ef6ba65826c0cd554d208bb).
Svg.Custom, copyright © Wiesław Šoltés 2026, [source for 5.1.1](https://github.com/wieslawsoltes/Svg.Skia/tree/3261e036769d0deba1f621265c7ab7000e3ce470) and [source for 5.2.5](https://github.com/wieslawsoltes/Svg.Skia/tree/fae8a41cef7c5170eba753535b17672ade7d7f63).

The macOS icon artwork identified in assets/macos/product-identity.json
remains under the MIT license. No trademark rights are granted.
The following notice applies to that artwork and preserves the terms of
earlier MIT distributions of Asura.

```text
MIT License

Copyright (c) 2026 Terion Labs

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Included materials

The application bundle also includes:

- `ASURA-LICENSE.txt`, the GNU Affero General Public License version 3;
- `AVALONIA-NATIVE-LICENSE.txt` beside the macOS native bridge, rebuilt from
  Avalonia 12.2.2 commit `544998eebf83ef4682b3201b40118a5554f9a69d` with
  the file-dialog class namespace fix;
  `avalonia-native-build-receipt.json` records its source and payload hashes;
- `SMBLIBRARY-LGPL-3.0.txt`, `GPL-3.0.txt`, exact source provenance, and
  Native AOT replacement instructions for SMBLibrary 1.5.8.1;
- `DOTNET-LICENSE.txt` and `DOTNET-THIRD-PARTY-NOTICES.txt` for the
  self-contained .NET runtime;
- the ASP.NET Core runtime pack's `LICENSE.txt` and `THIRD-PARTY-NOTICES.TXT`
  in the managed evidence directory, including assemblies supplied by that
  runtime instead of separate NuGet packages;
- `GHOSTTY-LICENSE` for the pinned libghostty-vt source snapshot (commit
  `08f039fbb3dea9c6b1cdb5ff4550666598122346`);
- `AGENT-DESKTOP-LICENSE` (Apache-2.0) for the pinned agent-desktop 1.2.0
  desktop automation library and its helper (commit
  `2b0a7334fc111730454b726e6800aa41cdafc093`), with
  `AGENT-DESKTOP-THIRD-PARTY-NOTICES.md` for the Rust crates linked into them
  and `RUST-STANDARD-LIBRARY-COPYRIGHT.html` for the Rust 1.89.0 standard
  library;
- `JetBrainsMono-OFL.txt` for the embedded JetBrains Mono 2.304 regular,
  bold, italic, and bold-italic terminal faces;
- `CEF-LICENSE.txt` and `Chromium-CREDITS.html` for the pinned Chromium
  Embedded Framework runtime;
- `Exclr8CEF-MIT.txt` for Asura's pinned, patched Exclr8CEF binding;
- `runtimes/osx-arm64/native/THIRD-PARTY-NOTICES.md` and
  `runtime-dependencies.txt` for the separately receipted native SQL language
  worker closure;
- Lucide `panel-left-close`, `panel-right-close`, `panel-bottom-close`,
  `panel-top-close`, and `fullscreen` vector geometry under the ISC license;
- Mozilla Readability 0.6.0, embedded for browser-side article extraction,
  under the Apache-2.0 license (retained at
  `src/Asura.Browser/Assets/Readability.LICENSE.md`);
- package-specific copyright and repository metadata in the corresponding
  NuGet packages.

The pinned Ghostty resources also contain Bash and Zsh integration derived in
part from Kitty under GPL-3.0-or-later, as declared in those files, and
`bash-preexec` under MIT. The package retains the source notices and GPLv3 text.
The current macOS `libghostty-vt.dylib` links only Apple's system
`libSystem.B.dylib`; it does not link the obsolete gettext `libintl` library.
The project owner accepts this exact pinned Ghostty and shell-resource closure
for macOS distribution. No independent legal review was obtained.

SMBLibrary 1.5.8.1 is recorded at exact upstream commit
`582635541d2ec0c84eac5f66cbebd41e2d35c7ae`, with a checked archive hash,
LGPLv3/GPLv3 texts, and instructions for rebuilding the Native AOT executable
with a modified library. Avalonia.Fonts.Inter 12.2.2 declares MIT for the
package but embeds Inter font binaries without an OFL file or
reserved-font-name notice in the NuGet archive. Upstream Inter is OFL-1.1 and
identifies `Inter` as a reserved font name. The project owner accepts the
documented SMBLibrary distribution path and the remaining Inter package
provenance uncertainty for this exact macOS closure. JetBrains Mono is tracked
separately by an exact source catalog, per-face hashes, build receipt, package
manifest, and retained OFL text.

The managed-component SBOM records engineering evidence. It is not legal
clearance. The exact macOS legal decision and every source record it reviewed
are bound by `MACOS-RELEASE-LEGAL.json`.

CEF is tracked separately by `cef-runtime-components.json`, a per-RID exact
build receipt, retained CEF license and Chromium credits, and a CEF-specific
SPDX document. Those artifacts preserve provenance; they are not legal
clearance by themselves. The project owner accepts the exact macOS CEF license
and generated Chromium credits and owns the security-update decision. Windows
and Linux remain outside this decision.

The native SQL language worker is tracked separately by its per-RID build
receipt, 48-entry runtime dependency inventory, generated third-party notice,
and one explicit review exception for the unlicensed original BesselJ Fortran
source noted by Apache Commons Math 3.6.1. Those components are intentionally
not duplicated in the managed NuGet table below. The project owner accepts the
recorded provenance exception for the exact macOS SQL worker closure.

The agent-desktop library and helper are tracked separately by
`native-desktop-automation-components.json`, a per-RID build receipt and file
manifest, the retained Apache-2.0 license, a third-party notice generated from
the locked crate graph of each build, and the Rust standard library's own
notices. Upstream ships no NOTICE file. Those crates are intentionally not
duplicated in the managed NuGet table below. Those artifacts preserve
provenance; they are not legal clearance. The project owner has not accepted
this component: its catalog is `BLOCKED` pending review. That state is a
record and does not stop publication.

SPDX license texts are available from <https://spdx.org/licenses/>.
The table below is the conservative managed third-party inventory in the
current `osx-arm64` release catalog. It contains the NuGet package closure and
the two separately licensed Exclr8CEF binding projects.
First-party Asura project assemblies are omitted; the self-contained
.NET runtimepack is indexed by the retained .NET license and notice files
rather than duplicated here.

This inventory is RID-specific. Every other release RID must regenerate and
validate its own exact managed-component catalog and SBOM against its publish
output before distribution. This table does not claim a cross-target inventory
and does not substitute for the release's exact native software bill of
materials and platform-specific owner decision.

Microsoft.Identity.Client.NativeInterop 0.20.8 supplies the MSAL broker runtime
under the MIT license. Its package LICENSE is retained with the managed notices.

Microsoft.Data.SqlClient, SSH.NET and SharpCompress use unmodified NuGet packages.
Their managed SPDX records bind the package hash, license evidence and published
assets. SqlClient's retained TDS test-server sources are test-only and are not
part of the application or on-demand backend distribution. The backend keeps
its own .NET runtime and dependency notices beside its verified Linux payload.

| Package | Version | License |
|---|---:|---|
| `AWSSDK.Core` | `4.1.100.1` | Apache-2.0 |
| `AWSSDK.S3` | `4.1.100.1` | Apache-2.0 |
| `AngleSharp` | `1.5.2` | MIT |
| `Apache.Arrow` | `23.0.0` | Apache-2.0 |
| `Apache.Arrow.Scalars` | `23.0.0` | Apache-2.0 |
| `Avalonia` | `12.2.2` | MIT |
| `Avalonia.AvaloniaEdit` | `12.0.0` | MIT |
| `Avalonia.Controls.ColorPicker` | `12.2.2` | MIT |
| `Avalonia.Controls.DataGrid` | `12.1.2` | MIT |
| `Avalonia.Desktop` | `12.2.2` | MIT |
| `Avalonia.Fonts.Inter` | `12.2.2` | MIT |
| `Avalonia.FreeDesktop` | `12.2.2` | MIT |
| `Avalonia.FreeDesktop.AtSpi` | `12.2.2` | MIT |
| `Avalonia.HarfBuzz` | `12.2.2` | MIT |
| `Avalonia.Native` | `12.2.2` | MIT |
| `Avalonia.Remote.Protocol` | `12.2.2` | MIT |
| `Avalonia.Skia` | `12.2.2` | MIT |
| `Avalonia.Themes.Fluent` | `12.2.2` | MIT |
| `Avalonia.Win32` | `12.2.2` | MIT |
| `Avalonia.X11` | `12.2.2` | MIT |
| `AvaloniaEdit.TextMate` | `12.0.0` | MIT |
| `Azure.Core` | `1.50.0` | MIT |
| `Azure.Identity` | `1.17.1` | MIT |
| `BouncyCastle.Cryptography` | `2.7.0` | MIT |
| `ClickHouse.Client` | `7.14.0` | MIT |
| `Dock.Avalonia` | `12.2.0` | MIT |
| `Dock.Avalonia.Themes.Fluent` | `12.2.0` | MIT |
| `Dock.Controls.DeferredContentControl` | `12.2.0` | MIT |
| `Dock.Controls.ProportionalStackPanel` | `12.2.0` | MIT |
| `Dock.Controls.Recycling` | `12.2.0` | MIT |
| `Dock.Controls.Recycling.Model` | `12.2.0` | MIT |
| `Dock.MarkupExtension` | `12.2.0` | MIT |
| `Dock.Model` | `12.2.0` | MIT |
| `Dock.Model.Inpc` | `12.2.0` | MIT |
| `Dock.Settings` | `12.2.0` | MIT |
| `DuckDB.NET.Bindings.Full` | `2.0.1` | MIT |
| `DuckDB.NET.Data.Full` | `2.0.1` | MIT |
| `ExCSS` | `4.3.2` | MIT |
| `Exclr8Cef` | `0.8.0` | MIT (vendored project; see `Exclr8CEF-MIT.txt`) |
| `Exclr8Cef.WebView` | `0.8.0` | MIT (vendored project; see `Exclr8CEF-MIT.txt`) |
| `FirebirdSql.Data.FirebirdClient` | `10.3.4` | NOASSERTION (nuspec file: `license.txt`) |
| `FluentFTP` | `55.1.0` | MIT |
| `FluentIcons.Avalonia` | `2.1.345` | MIT |
| `FluentIcons.Common` | `2.1.345` | MIT |
| `FluentIcons.Resources.Avalonia` | `2.1.345` | MIT |
| `HarfBuzzSharp` | `14.4.0` | MIT |
| `HarfBuzzSharp.NativeAssets.macOS` | `14.4.0` | MIT |
| `LiteDB` | `5.0.21` | MIT |
| `Magick.NET-Q8-AnyCPU` | `15.1.2` | Apache-2.0 |
| `Magick.NET.Core` | `15.1.2` | Apache-2.0 |
| `Markdig` | `1.6.0` | BSD-2-Clause |
| `Mermaider` | `0.20.2` | MIT |
| `MicroCom.Runtime` | `0.11.7` | MIT |
| `Microsoft.Bcl.AsyncInterfaces` | `8.0.0` | MIT |
| `Microsoft.Data.SqlClient` | `6.1.8` | MIT |
| `Microsoft.Data.Sqlite.Core` | `11.0.1` | MIT |
| `Microsoft.Extensions.AI.Abstractions` | `11.1.0` | MIT |
| `Microsoft.IO.RecyclableMemoryStream` | `3.0.1` | MIT |
| `Microsoft.Identity.Client` | `4.84.2` | MIT |
| `Microsoft.Identity.Client.Extensions.Msal` | `4.78.0` | MIT |
| `Microsoft.IdentityModel.Abstractions` | `8.14.0` | MIT |
| `Microsoft.IdentityModel.JsonWebTokens` | `7.7.1` | MIT |
| `Microsoft.IdentityModel.Logging` | `7.7.1` | MIT |
| `Microsoft.IdentityModel.Protocols` | `7.7.1` | MIT |
| `Microsoft.IdentityModel.Protocols.OpenIdConnect` | `7.7.1` | MIT |
| `Microsoft.IdentityModel.Tokens` | `7.7.1` | MIT |
| `Microsoft.SqlServer.Server` | `1.0.0` | MIT |
| `ModelContextProtocol` | `2.5.0` | Apache-2.0 |
| `ModelContextProtocol.AspNetCore` | `2.5.0` | Apache-2.0 |
| `ModelContextProtocol.Core` | `2.5.0` | Apache-2.0 |
| `MySqlConnector` | `3.0.0` | MIT |
| `NodaTime` | `3.2.2` | Apache-2.0 |
| `Npgsql` | `11.0.0` | PostgreSQL |
| `Onigwrap` | `1.0.11` | MIT |
| `Oracle.ManagedDataAccess.Core` | `23.26.401` | NOASSERTION (nuspec file: `LICENSE.txt`) |
| `PDFtoImage` | `6.1.0` | MIT |
| `Porta.Pty` | `1.0.7` | MIT |
| `RESPite` | `3.6.0` | MIT |
| `ReverseMarkdown` | `6.4.1` | MIT |
| `SMBLibrary` | `1.5.8.1` | LGPL-3.0-or-later |
| `SQLite3MC.PCLRaw.bundle` | `2.8.0` | MIT |
| `SQLite3MC.PCLRaw.lib` | `2.8.0` | MIT |
| `SQLite3MC.PCLRaw.provider` | `2.8.0` | MIT |
| `SQLitePCLRaw.core` | `3.0.5` | Apache-2.0 |
| `SSH.NET` | `2026.0.1` | MIT |
| `SharpCompress` | `0.50.12` | MIT |
| `ShimSkiaSharp` | `5.2.5` | MIT |
| `SkiaSharp` | `4.159.0` | MIT |
| `SkiaSharp.NativeAssets.macOS` | `4.159.0` | MIT |
| `SshNet.Agent` | `2026.0.0` | MIT |
| `StackExchange.Redis` | `3.6.0` | MIT |
| `Sugiyama` | `0.20.2` | MIT |
| `Svg.Animation` | `5.2.5` | MIT |
| `Svg.Controls.Skia.Avalonia` | `12.2.0.1` | MIT |
| `Svg.Custom` | `5.2.5` | MS-PL |
| `Svg.Model` | `5.2.5` | MIT |
| `Svg.SceneGraph` | `5.2.5` | MIT |
| `Svg.Skia` | `5.2.5` | MIT |
| `Sylinko.CSharpMath.Avalonia` | `12.0.0` | MIT |
| `System.ClientModel` | `1.8.0` | MIT |
| `System.Configuration.ConfigurationManager` | `9.0.21` | MIT |
| `System.Diagnostics.PerformanceCounter` | `8.0.0` | MIT |
| `System.DirectoryServices.Protocols` | `8.0.2` | MIT |
| `System.IO.Hashing` | `11.0.0` | MIT |
| `System.IdentityModel.Tokens.Jwt` | `7.7.1` | MIT |
| `System.Memory.Data` | `8.0.1` | MIT |
| `System.Security.Cryptography.ProtectedData` | `10.0.16` | MIT |
| `TextMateSharp` | `2.0.5` | MIT |
| `TextMateSharp.Grammars` | `2.0.5` | MIT |
| `Tmds.DBus.Protocol` | `0.95.2` | MIT |
| `Vanara.Core` | `4.2.1` | MIT |
| `Vanara.PInvoke.Kernel32` | `4.2.1` | MIT |
| `Vanara.PInvoke.Shared` | `4.2.1` | MIT |
| `Velopack` | `1.2.161` | MIT |
| `bblanchon.PDFium.macOS` | `160.0.8193` | Apache-2.0 |
| `Fractions` | `8.3.2` | MIT |
| `KubernetesClient.Aot` | `21.0.41` | Apache-2.0 |
| `YamlDotNet` | `18.1.2` | MIT |
| `AWSSDK.Extensions.Numerics` | `4.1.100` | Apache-2.0 |
| `Microsoft.Bcl.Memory` | `11.0.1` | MIT |
| `Microsoft.Extensions.ObjectPool` | `11.0.1` | MIT |
| `Microsoft.Extensions.Caching.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.Configuration.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.DependencyInjection` | `11.0.1` | MIT |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.Diagnostics.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.FileProviders.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.Hosting.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.Logging.Abstractions` | `11.0.1` | MIT |
| `Microsoft.Extensions.Options` | `11.0.1` | MIT |
| `Microsoft.Extensions.Primitives` | `11.0.1` | MIT |
| `System.Diagnostics.DiagnosticSource` | `11.0.1` | MIT |
| `Microsoft.Identity.Client.Broker` | `4.84.2` | MIT |
| `Microsoft.Identity.Client.NativeInterop` | `0.20.8` | NOASSERTION (nuspec file: `LICENSE`) |
## Lucide icon geometry

The Dock drop-target vectors are adapted from Lucide Icons.

ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH
REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY
AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT,
INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM
LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR
OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR
PERFORMANCE OF THIS SOFTWARE.

This notice is informational and is not legal advice. It must not be used as
evidence that the M4 release license gate is complete.

Kubernetes API access uses the unmodified official `KubernetesClient.Aot` package.
Its static-generator dependency is build-only and is absent from the published
managed dependency closure. Helm is supplied by the selected execution environment;
Asura does not bundle a Helm executable in this change.
