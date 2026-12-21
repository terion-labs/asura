# Development and installed application storage

Ordinary builds, including `dotnet run --configuration Release`, use a separate
development namespace. They never import the installed application's database,
browser archives, or keys. This intentionally starts development with a fresh
profile.

| Storage | Installed app | Development |
| --- | --- | --- |
| macOS Application Support, Caches, Logs directory | `Asura` | `Asura Development` |
| Windows local application directory | `Asura` | `Asura Development` |
| Linux XDG application directory | `asura` | `asura-development` |
| OS vault service | `sh.asura` | `sh.asura.development` |
| Temporary browser working-tree parent | `Asura` | `Asura Development` |
| macOS bundle identifier | `sh.asura` | `sh.asura.development` |

Database, startup protection, browser archives, VPN state, SDK workspace disks,
and single-instance coordination inherit the data root. Encryption and stored
connection credentials inherit the vault service. Account names can stay the
same because the vault service distinguishes their owners.

`scripts/package-macos.sh` explicitly passes `AsuraProductionBuild=true`
to both managed-evidence and Native AOT publishing. Do not pass this property
to development builds or tests. Production retains its existing paths and keys.

Release rehearsal uses a temporary signing keychain, passed explicitly to signing
and notarization. It must never become the user's default keychain. Otherwise,
an unrelated app can create a key in that temporary keychain and lose it when
the rehearsal deletes the keychain.

## Linux upgrades

Linux packages including v0.1.115 used the development identity. Both Linux
release architectures now opt into production storage. The package builder
reads the compiled constants from the managed assembly, and the release jobs
compare that file with the copies in the AppImage and installed Debian package.
Ordinary local builds continue to use the development identity.

When the older profile has a database, browser state or vault data, packaged
Asura asks before opening either profile. This applies even if the standard
profile already exists. Quit leaves both profiles untouched.

- **Older profile** uses the existing data, browser state, caches, logs, keyring
  service and instance lock in place. It still shares those resources with
  development builds. Only choose it if you trust the profile and the local
  builds that use it. Quit the previous app before switching versions.
- **Standard profile** opens the separate production identity. If the profile
  is new it will be empty. The old profile stays in place.
- The choice never copies, merges or deletes files in either profile. The
  existing unlock flow still requires the original keyring or passphrase.
  If your keyring is locked, unlock it before retrying. A missing old
  profile after opt-in must be restored or the choice reset. While the
  selection is unreadable, Open Recovery Workspace uses separate recovery
  storage beside the standard profile and leaves the selection unchanged.

To change the choice, quit all instances. Move only the selection file
`${XDG_DATA_HOME:-$HOME/.local/share}/.asura-profile/selection` to a backup
location, then reopen Asura. The question returns if the older data is present.
The selection file contains only the chosen directory name. Resetting the choice
does not undo edits or database schema changes made while using a profile.
Back up data before a version downgrade.

## Release size reports

The release job publishes `Asura-package-sizes.json` and a checksum. It records
actual portable archive lengths, logical regular-file bytes and per-component
raw DEFLATE estimates for the macOS ZIP and both Linux tarballs. Component
estimates compress each file independently at level 6. They exclude container
overhead, shared compression history, links and ZIP resource metadata. The
previous published inventory provides the baseline when available.

The DuckDB row bounds the raw payload that a separate worker could save.
A worker would also need a signed binary, matching versions, an offline option,
first-use and update measurements, license coverage and rollback tests. These
reports leave the bundled database and browser engines available offline.
