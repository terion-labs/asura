# Avalonia Native for macOS

Avalonia.Native 12.2.2 includes the accessibility ownership and Metal resize
fixes that Asura previously carried as source patches. The build still applies
the file-dialog class namespace fix before signing to avoid a collision with
Chromium.

The NuGet package identifies source revision
`544998eebf83ef4682b3201b40118a5554f9a69d`. The build verifies the archive
SHA-256 and checks that the managed packages and native COM ABI use the
same version.

`avalonia-native.h` is generated from that revision’s
`src/Avalonia.Native/avn.idl` with MicroCom.CodeGenerator.MSBuild **0.11.7**.
Run the `GenerateMicroComItems` target with `CppHeaderPath` pointing to the
output and `CppSmartPointerWrappers="true"` on the `MicroComIdl` item, as in
upstream’s `native/Avalonia.Native/Avalonia.Native.macOS.proj`. Strip trailing
whitespace from the output. Keeping the generated header here avoids restoring
the upstream build toolchain during packaging. The header and source retain
Avalonia’s MIT license in `LICENSE`.

Run `./scripts/prepare-avalonia-native-macos.sh` to build the universal arm64/x64
library and run the native regressions. It requires full Xcode, uses the existing
macOS toolchain selector, and caches by source inputs and toolchain. Passing a
copied `libAvaloniaNative.dylib` path installs the verified library, license and
receipt. The existing class namespace fix still runs before signing; development,
release and native browser acceptance bundles all use this path. The full
repository gate runs the native regressions on macOS.

## Accessibility lifetime

The managed peer now clones the reference passed to `SetNode`. The node
holds a weak reference to the Objective-C element. When an element is
recreated, `AvnAutomationNode::Bind` attaches the existing node to it.
The test peer models that ownership with a `ComPtr`. The lifetime regression
checks 2,000 refreshes, exact reference counts, release of removed elements
and recreation while the peer survives.

The original 12.0.5 measurements below used a real Avalonia window with two `CodePreviewView` and two `CodeEditBox` controls
and 1,000 replacements of an 800-line synthetic resource:

| Build | Retained managed growth after collection |
| --- | ---: |
| Original controls and native library | 705.8 MiB |
| Undo retention repaired | 192.3 MiB |
| Undo and native accessibility repaired | 2.7 MiB |

A longer run of the prepared universal library retained **3.9 MiB after 10,000
refreshes**, with 234 MiB process RSS. The native scrollbar remained operable
through accessibility after the refresh test.

These are controlled reproduction results, not a memory ceiling for a user's
workspace. The user's production process was inspected only through aggregate
memory counters; its private heap was not dumped or uploaded.

## Window resizing

The compositor passes pixel dimensions and scaling to `BeginDrawing` on
each frame. The native bridge resizes the drawable before acquiring it, even
when the first frame after a resize runs on a background thread.

`tests/metal-resize.mm` checks session and real texture dimensions after an
abrupt 800×600 to 1200×450 resize, coalesced resizes, backing-scale changes
and a 1×1 surface. It alternates drawing threads and checks that presentation
returns to asynchronous mode. Only hosts without a Metal device skip the GPU
test. Any drawing or bridge failure on a Metal-capable host fails the gate.
