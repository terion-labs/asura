# Credentials in the workspace

The [native credential library](../workspace-credentials.md) follows the [viewer prototype](password-manager-viewer.html) with scoped stores, **Favorites**, **In Use**, per-store locking and a separate approval step. You can search the current site and fill once without saving a link. KeePassXC Browser uses the extension’s native protocol. KeePassXC files, 1Password and Bitwarden use their official command-line tools. PostgreSQL links remember a workspace preference for one-time tests. The offline study below also explores SSH and file connections and an embedded passkey prompt. This build opens passkey sign-in in the default browser.

[Open the workspace prototype](credential-workspace.html) locally · [Provider research and storage design](password-managers.md) · [Full viewer study](password-manager-viewer.html)

**Put a key in the top-right toolbar.** One click opens a drawer for the active panel. The top shows the destination and requested action. Below it are matches from this workspace, then global stores. **Stores & entries** opens management and search in the same place. A key beside a specific field takes the same route with that field selected.

![Finance workspace with Reporting active, the Dispatch browser visible and credentials grouped by scope](credential-workspace.png)

This is an offline interaction study with synthetic data. It simulates permission prompts, connections, pages, codes and authenticators. No actual browser form, terminal, database, provider or OS account is contacted. The separate viewer study explores a larger library. Its sample state is independent.

## How it should feel

- **New connection** · Choose a credential, review the endpoint and connect once. Optionally remember the link for this workspace. Saving a link in an editor remains a separate action that never connects.
- **Repeat connection** · The saved choice appears beside Connect. Connect opens its review directly. One confirmation, plus any provider prompt. A user can pick a different credential for this attempt without overwriting the link.
- **No compatible target** · Offer store management and explain what is missing. Never turn the key into a paste button. Never send a credential just because the user focused a panel.
- **Locked source** · Show the enrolled store and its scope without counts or match hints. Unlock only on request. Rebuild the choices after unlock. A different source cannot take over a failed or missing link.
- **Space and keyboard** · Keep the target visible. Dock beside both panels when space allows, beside the active panel at medium widths, and show a sheet with the destination repeated at narrow widths. Arrow keys move through entries, Enter reviews and Escape dismisses. Restore focus to the invoking control in the native UI. Announce the account, role, scope and destination without announcing a secret.

Place the key in [WorkspaceTitleBarActions](../../src/Asura.App/Views/WorkspaceView.axaml) between network and agent. Keep it there with or without the workspace rail. Route Settings, command palette and toolbar through one host-owned coordinator. Bring the full viewer forward only for explicit management. Keep provider prompts out of guest processes and the web page. Never expose an unlock status or match count on the toolbar.

## Stores and permissions

A **store** is one Asura enrollment of a file, manager account, collection or Asura-owned credential group. Give each enrollment a device-local ID and an explicit visibility choice. Default to the active workspace. Global requires a deliberate choice. With no active workspace, offer global stores only. Global means every workspace in this local Asura profile. It implies no team sharing or sync.

| Active context | Global store | Finance store | Engineering store |
| --- | --- | --- | --- |
| Finance | Visible | Visible | Hidden |
| Engineering | Visible | Hidden | Visible |
| No workspace | Visible | Hidden | Hidden |

Scope governs Asura’s discovery and dispatch. A manager may grant wider access to the host. A separate enrollment of the same vault is not an independent security compartment. A workspace with host shell access can also have independent access to user tools. For mutually untrusted workloads use separate OS identities or isolation and separate provider accounts.

1. **Apply visibility before search and before use.** Test the caller’s active workspace ID and store scope, then source state, allowed role, target and revision. Keep source labels, search results, recents, favorites, counts and dependency names out of other workspaces. Global entries can be reused. Show only current-workspace dependencies in ordinary views.
2. **Bind separately.** Use a protected local record for workspace ID, profile or browser context, store ID, stable item and field, operation, approved destination and revision. A remembered choice for a shared connection belongs to the workspace that made it. The shared definition must never carry a private locator. Other workspaces see an unconfigured choice. Changing a store’s visibility never promotes its bindings.
3. **Invalidate pending work.** A panel key captures the real initiating panel and field before focus moves into the drawer. A different panel, workspace, origin, document, route or field invalidates that request. Discard late results even if the user switches back. Clear the old drawer, query and temporary selections. An already submitted login cannot be recalled. A deliberate move of a live authenticated panel across workspaces should disconnect or require an explicit session transfer policy. Never carry the original workspace’s approval across.
4. **Review scope changes.** Show old and new visibility and affected links in the current workspace. Warn that links in other workspaces also stop working, without disclosing their names. On confirmation lock the enrollment, bump its revision and invalidate all bindings. Require fresh selection. Never edit or delete the manager’s original item. Lock all ends Asura-owned access across this profile. It cannot terminate a provider’s global session or an already established connection.
5. **Preserve explicit ownership.** [DefinitionCatalogSnapshot](../../src/Asura.Application/DefinitionCatalogSnapshot.cs) can treat a deleted owner as shared and offer existing connections after a tab moves. Credential stores need stricter semantics. Represent Global and Workspace(id) explicitly. A missing owner suspends the store. Undo can restore ownership in a locked state. Final deletion cleans up only Asura’s enrollment and links. Duplication, export or import copies no authorizations. A workspace rename preserves its ID.

## What each panel requests

| Surface | Entry point and action | Guard |
| --- | --- | --- |
| Database | Add the key to [the password prompt](../../src/Asura.App/Views/DatabasePasswordPromptDialog.axaml) and [connection editor](../../src/Asura.App/Views/ConnectionEditorDialog.axaml). Choose once or remember for this workspace. | Start with the [single PostgreSQL test](password-managers.md#first-password-consumer--a-direct-postgresql-test). Show the actual database, user, endpoint and TLS policy. Keep passwords out of recovery. |
| Terminal | At SSH connect, pick a manager-backed agent identity by verified fingerprint. | Preserve host-key verification. No generic injection into a running shell. A future keyboard-interactive code needs a trusted authentication exchange and its own review. |
| Files | In the [connection selector](../../src/Asura.App/Views/Components/PanelConnectionSelectorView.axaml), show a key for an authentication challenge. The study uses SFTP. | Bind the intended file provider, host, port, user and server identity. Reusing an SSH profile requires the approved role. |
| Browser | In [browser chrome](../../src/Asura.App/Views/RuntimePanels/BrowserRuntimePanelView.axaml), offer the exact field action for a verified page or the current passkey request. | Block untrusted frames, navigation races, hidden targets and conflicting automation. Never submit a filled form automatically. |
| Git and other consumers | Later, offer the same picker in [Git HTTPS authentication](../../src/Asura.App/Views/GitCredentialDialog.axaml). Redis, VPN, Kubernetes and API tokens each need their own typed role. | No ambient environment variables or generic access for agents, MCP or extensions. No assumption that browsers, Git or terminals share an authentication context. |

The prototype uses representative destinations and fixed host trust. The native coordinator must derive them from trusted runtime state. Enforce the [agent observation and process boundaries](password-managers.md#isolation-and-verification) throughout the manager prompt, sensitive page state and any native dialog.

## One-time codes

![A separate code approval beside the Dispatch verification screen](credential-otp.png)

The study focuses on **TOTP**. After filling a password, the user continues on the site. At a verification field, offer a matching account and mark the previous source as a suggestion. A separately enrolled authenticator is valid. Require explicit selection and approval of the code. Keep issuer and account distinct from a matching display name. Never combine both approvals or require both factors to live in one store.

- Request only the current code. Candidate routes include [1Password’s OTP output](https://www.1password.dev/cli/reference/management-commands/item), [Bitwarden’s TOTP getter](https://github.com/bitwarden/clients/blob/85ec15a97f9f138af9c040a4b2cd0d4afc07e174/apps/cli/src/commands/get.command.ts) and [KeePassXC’s get-totp](https://github.com/keepassxreboot/keepassxc-browser/blob/develop/keepassxc-protocol.md). Qualify each version, account entitlement and policy. No seed or provisioning URI in the host UI. The initial direct KDBX reader offers passwords only.
- Show remaining time only when reliable. [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238) recommends a 30-second step but deployments can differ. The mock uses a sample countdown. If validity is unknown, request just in time and omit the countdown. Expired or nearly expired codes require a fresh request. Discard on cancel, navigation or uncertain delivery. No clipboard, logs, replay or automatic submit.
- HOTP counters, recovery codes, push approvals and codes delivered by email or SMS have different semantics. Keep them outside the TOTP action.

## Passkeys

A passkey is available through a **live browser request**. There is no generic passkey field in a database, SSH or password picker. The site initiates authentication or registration via [WebAuthn](https://www.w3.org/TR/webauthn-3/). The browser validates the origin and relying party ID. Show both separately. The relying party ID can be a parent domain under WebAuthn rules. Never reconstruct it from a display string.

- The system or provider chooser owns account selection, user verification and private keys. The browser returns the response only to the initiating request. The study simulates sign-in and creation separately. In production avoid an extra Asura prompt when the trusted browser chooser already supplies adequate context.
- Workspace visibility can restrict Asura’s own integrations and saved hints. **It cannot partition an OS authenticator.** A user can see additional accounts in the system chooser. If a workspace requires a strictly confined provider and that cannot be guaranteed, disable that route.
- [KeePassXC’s protocol](https://github.com/keepassxreboot/keepassxc-browser/blob/develop/keepassxc-protocol.md) names registration and authentication requests. This alone establishes no support in Asura’s packaged CEF runtime. Test the signed app per OS with a disposable relying party, actual user verification, cancellation, timeouts, conditional UI, wrong origins, cross-frame requests and navigation. Never emulate WebAuthn by injecting JavaScript, reading keys or relaying assertions through agent tools.
- On unsupported builds offer a fresh sign-in in a supported browser where appropriate. Never promise to transfer an existing session, request or cookies. On cancellation report the outcome without automatically falling back to passwords. Interrupted registration may already have created a credential, so check the site and provider before retrying.

## Walkthrough and evidence

Automated offline Chromium checks on the HTML study passed for the following cases. These are interaction tests. No human usability study or live authentication took place.

| Exercise | Observed in the study |
| --- | --- |
| Open Finance, choose the toolbar key, remember Orders reader and reconnect | Review opens directly on reconnect. Switching to Engineering during approval closes it and hides the private entry. |
| Remember a global credential in Finance, open the same target in Engineering | The credential is visible. The Finance choice does not authorize a connection in Engineering. |
| Add a workspace store, add a global store and restrict it | The first defaults to the active workspace. Only the global sample appears across workspaces until restricted. |
| Promote Team.kdbx and lock stores | Promotion clears the link and hides entries pending unlock. Locking removes names from the picker. |
| Choose a Terminal agent identity and Files SFTP password | Each leads to a separate simulated session. |
| Fill a password, continue, expire the code and request another | The expired action cannot fill. A fresh approval fills a mask. The site still requires Verify. Switching workspaces drops the review. |
| Sign in with a passkey, create one, cancel, change workspace during approval or simulate unavailable support | Success, cancellation and unsupported states are distinct. No password fallback. |
| Arrow keys, Enter, Escape and widths from 320 to 1440 pixels | Keyboard review and dismissal worked. The drawer fit horizontally. Native focus and screen-reader behavior still need qualification. |

Track native scope and panel integration in **asura-pwm5**, and browser OTP and WebAuthn qualification in **asura-pwm6**.
