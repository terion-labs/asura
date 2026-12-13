# Design QA review tool

The optional visual review tool renders the real Avalonia views with deterministic,
synthetic fixtures. It is offline, reads no user profile or secret store, opens
no terminal or browser service, and labels its window `Asura · design QA`.
`./scripts/check-design-qa.sh` compares the implementation with the committed
reference at the identical route, content, interaction, viewport, and appearance.

This comparison is not a CI or release gate. Product design evolves independently
of the committed reference images, so a mismatch is review evidence rather than a
correctness failure. Run it explicitly when reviewing or intentionally updating
the visual references.

## Accepted matrix

| Concern | Accepted capture |
| --- | --- |
| Canonical viewport | `workspace` at 1440 × 900 |
| Minimum viewport | `workspace-minimum` at 1080 × 680 |
| Dark, 100% text | `design-system` |
| Light | `design-system-light` |
| High contrast | `design-system-high-contrast` |
| 200% text | `design-system-scale-200` |
| 250% text | `design-system-scale-250` |
| Keyboard focus | `settings-appearance-focused` |
| Empty, loading, offline, permission, unsupported, stale, partial, conflict, retry, terminal error, cancelled, and destructive states | `design-system` variants |

## Primary-surface ledger

| Surface | Accepted captures |
| --- | --- |
| Workspace shell and terminal chrome | `workspace`, `workspace-minimum` |
| Agent | `workspace-agent` |
| File viewer | `workspace-file-viewer` |
| Browser | `workspace-browser` |
| Statistics and process monitor | `workspace-statistics`, `workspace-process-monitor` |
| Docker | `workspace-docker` |
| Git | `workspace-git` |
| Database | `workspace-database` |
| Redis | `workspace-redis` |
| Settings | `settings-appearance`, `settings-appearance-override` (the appearance override open as an unframed row of the Theme plate), `settings-language-region` (the Appearance page scrolled to its last group: Language, Region and Time format with the sample line), `settings-workspaces`, `settings-networking`, `settings-terminal`, `settings-quick-terminal`, `settings-keybindings`, `settings-files`, `settings-git`, `settings-notifications`, `settings-agent`, `settings-mcp`, `settings-secrets`, `settings-secrets-full` (the whole page: the shared credentials, each with what uses it, and the workspaces that keep credentials of their own), `settings-diagnostics`, `settings-about` |
| About window | `about-window` |
| Terminal find bar and copy mode (real overlay over a sample screen, no session) | `terminal-find-bar`, `terminal-copy-mode` |
| Workspace isolation and networking | `settings-workspace-editor-isolated` (isolation, runtime image, and host mounts), `settings-workspace-editor-networking` (the editor's Network tab: the workspace's own route setting and the routes it offers, one of them a route only this workspace has), `settings-workspace-editor-networking-default` (the same tab following the app default), `settings-networking-editor` (the route editor dialog) |
| Workspace connections | `settings-workspace-editor-connections` (the editor's Connections tab on a workspace with two connections of its own and the credentials stored for its connection and its route, over the count of shared ones), `settings-workspace-editor-connections-empty` (the same tab on a workspace that has none), `settings-connections` (the shared connections in Settings, which leaves the owned ones out) |
| Shortcut recorder, SSH host-key review, and credential editor dialogs | `dialog-shortcut-recorder` (as it opens, nothing recorded), `dialog-shortcut-recorder-reserved` (⌘Space sent through the real key handler; on macOS the recorder warns that Spotlight takes it), `dialog-ssh-host-key-first-seen` (Trust Host Key is the default button), `dialog-ssh-host-key-changed` (Replace Trusted Key is destructive and no button is the default), `dialog-secret-editor-new` (a credential nothing uses yet; the editor has no create mode, so this is the state right after one is stored), `dialog-secret-editor-existing` (a credential two connections use, with a replacement value typed) |
| Command palette, Add Panel menu, and Layout Designer window | `overlay-command-palette`, `overlay-new-panel`, `overlay-layout-designer` |
| Shared components and semantic states | `design-system` appearance matrix |

## Explicit blockers and platform adaptations

- Native terminal cells and live browser documents are adapter-owned surfaces.
  The headless gate accepts their Avalonia chrome and explicit unavailable state;
  live renderer behavior remains covered by the platform acceptance runners.
- The harness models the current macOS product profile and host accent. Future
  Windows and Linux adaptations are intentionally outside this milestone.
- Native title-bar controls are absent from headless application captures. The
  separate website export adds deterministic macOS traffic lights only for site
  artwork; those decorations are not an application reference.
- Floating native child surfaces are docked or captured as their real standalone
  Avalonia window because a window bitmap cannot include another platform surface.

## Languages

`./scripts/check-design-qa-locales.sh` draws every route in English and in each
shipped language, in SF Pro on macOS, and compares the layout audits the tool
writes beside its captures. It fails on a place where text fits in English and
not in another language: a label that ends in an ellipsis, runs past its box,
is broken in the middle of a word, has ink cut by what clips it, or pushes a
control out of its parent. Pixels are not compared, so the committed
references stay English. The captures at 200% and 250% text are compared like
the rest.

Like the reference comparison, it is run on demand and is not part of the
repository gate: all languages take about half an hour. A place that is right as it
is goes in `tools/Asura.DesignQa/locale-layout-allowlist.txt` with its reason.
The audit sees text blocks only. Text a control draws itself, such as the
terminal and the charts, is reviewed by eye.

## Appearance named-host checks

The deterministic review proves resource mapping and the preview/persistence
contract, but it does not prove a compositor or native settings notification.
Before release, a named interactive macOS host must verify all of the following
against one packaged build:

1. With a fresh profile and no workspace accent override, the current macOS
   accent appears in the main workspace, Quick Terminal, settings/dialogs, and
   newly opened sibling windows.
2. Changing the macOS accent while Asura is running updates those surfaces
   without replacing terminal session identities or losing scrollback.
3. An explicit saved application accent overrides macOS; selecting Follow host
   restores live macOS tracking.
4. High Contrast and Reduce Transparency replace native material with the opaque
   fallback in the main window and Quick Terminal, including native chrome and
   the docked agent surface. Re-enabling effects restores material without a
   terminal restart.
5. Appearance Preview reaches every open window and both terminal surfaces;
   Cancel restores the exact saved values and Apply survives restart.

Windows 11 and supported GNOME/KDE compositor behavior remains named-host work
for the later cross-platform milestone; a cross-RID build is not that evidence.

An intentional design deviation must be added here with its route and rationale
before its reference is approved.

## Kubernetes task layout review

See the current [Kubernetes visual QA report](../design-qa.md) for the supplied
Lens references, normalized comparisons, fixture disclosures, responsive checks,
and explicit platform adaptations.
