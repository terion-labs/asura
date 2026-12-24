# Workspace credentials

Select the **key** in the upper-right workspace toolbar, between the network indicator and the agent button. A key in a browser panel or an eligible PostgreSQL password prompt opens the same drawer. If the key is unavailable, unlock Asura and wait for active agent tasks to finish.

The picker shows logins for the active destination, with workspace entries before global entries and favorites first in each group. It combines saved links with live site matches from unlocked sources. Choose **[Add Store](#add-a-store-and-a-login)** to connect your first manager.

## Unlock from the picker

**Sources** lists connected external stores for the current workspace and global stores. Each row shows the store name, scope and access state. Asura’s own stores remain in **Stores & Entries**.

- Choose **Unlock** next to Bitwarden. Enter the master password in the row or use an active quick unlock. The picker searches for the displayed HTTPS site and offers matches immediately, including logins you have never linked. An empty search and a failed unlock have different messages.
- For 1Password and KeePassXC Browser, **Managed in app** means the desktop manager controls access. Choose **Unlock** to request access and check the site. The manager can ask for approval again. KeePassXC Browser needs an active site.
- For a KeePassXC file, unlock with the database passphrase and choose **Find Login** to search paths. File mode only shows saved links as site matches.
- **Lock** ends access to that source in Asura. Other open sources stay available. A manual lock clears the temporary PIN or **Keep unlocked** session. Touch ID stays configured and requires a fresh fingerprint. Unlocking a manually locked source can require local approval before the manager’s own sign-in step.

## Add a store and a login

Open **Stores & Entries** and choose **Add Store**. Pick a source, name the store and check **Available in**. The current saved workspace is the default. **Global** makes the store available in every workspace of this local Asura profile. Without a saved workspace, only **Global** is available. Each login inherits its store's scope.

Create your account or database in the password manager first. **Connect** lets Asura use an existing source. If a component is missing, choose **Set Up CLI…** to open the provider's instructions, then **Retry** after installation. See [tool locations](#tool-locations) below.

### Local storage

Choose Keychain on macOS, Credential Manager on Windows, Secret Service on Linux or the local vault for a passphrase-protected profile. Choose **Save**, then **New Login**. You can also start with **New Login** and choose a scope for your first local entry.

Enter a label, the HTTPS site, a username if available, the password and any notes. Choose **Save**. For a database login, the selected PostgreSQL profile supplies the destination and username. Asura reads its own entries only and requests biometric approval where available.

### KeePassXC · Browser

Open and unlock the database in [KeePassXC](https://keepassxc.org/download/). In its settings, enable [Browser Integration](https://keepassxc.org/docs/KeePassXC_UserGuide#_browser_integration). In Asura, choose **Connect**. Approve the pairing in KeePassXC and give it a recognizable name. Asura protects the pairing key separately from saved login details.

Keep KeePassXC running with the paired database active. This mode offers **Search This Site** for the active HTTPS page. It has no general vault search or PostgreSQL lookup. Asura uses the [KeePassXC-Browser protocol](https://github.com/keepassxreboot/keepassxc-browser/blob/5edba08b02333664b4282f2230d01b7a5316f23b/keepassxc-protocol.md) through the official native proxy. You don't need a browser extension inside Asura.

### KeePassXC · File

Choose a trusted local `.kdbx` file, enter its database passphrase and choose **Connect**. This read-only mode lists group and entry paths. **Search** filters those paths. Select one, supply the username and destination, then save the link. Review the file and path each time, since a different entry can occupy the same path. Duplicate paths are omitted.

Asura can reuse the passphrase for that store while the drawer stays open. File mode supports password-protected databases up to 128 MiB. Key files, hardware challenges and site searches are unavailable in this mode.

### 1Password

[Set up your account](https://support.1password.com/explore/get-started/) in the desktop app and enable [desktop authorization for 1Password CLI](https://www.1password.dev/cli/app-integration). In Asura, choose **Refresh**, select the account and choose **Connect**. Approve the desktop prompts.

Asura uses the official CLI to list [accounts](https://www.1password.dev/cli/reference/management-commands/account) and [login summaries](https://www.1password.dev/cli/reference/management-commands/item). It filters those summaries locally by title, username or site. Links retain the selected account, vault and item IDs. You don't need to type them. The CLI requests the selected password or current code at approval time.

### Bitwarden

1. Use an existing account or [create one with Bitwarden](https://bitwarden.com/help/create-bitwarden-account/). Choose the correct region, `https://vault.bitwarden.com` or `https://vault.bitwarden.eu`.
2. Enter the account email and master password, then choose **Connect**. If the [Bitwarden CLI](https://bitwarden.com/help/cli/) requests an authenticator or email code, the form changes to a verification step showing the account. Enter the six to eight digits and press **Continue** or Return. **Cancel** returns to sign-in. Other challenges, including API keys, security keys and method selection, are unsupported.
3. The store opens with its eligible Bitwarden logins in the middle column. Search by title, username or website. **Refresh** syncs the vault and reloads the list. Asura skips deleted items, items requiring a separate password prompt, items with restricted password visibility and entries without a password or code.
4. Select a login to see the account, website and whether it has a one-time code. On a matching HTTPS page, **Review…** rechecks the current site before offering a fill. Choose **Link Login** only if you want to keep a shortcut in Asura. A linked item appears once in the list.
5. After closing the drawer, choose **Unlock** beside the store in the picker or open **Stores & Entries** to browse its entire vault. You can set up quick unlock here or during sign-in. A lock icon means the list is unavailable until unlock. Saved shortcuts are still available for review.

The official CLI returns full items for listing. Asura reads the summaries, clears the response buffer and keeps the list in memory for the current drawer and unlocked store. The vault listing accepts up to 32 MiB of JSON. If listing fails, use **Find Login** for a narrower search. Quick searches return up to 100 results.

Asura maintains a separate encrypted CLI profile for each hosted region. All workspaces in this Asura profile share **one signed-in account per region**. Closing the drawer clears the list and the current approval. By default, the next visit requires the master password.

Each store stays tied to its original region and account. To switch accounts, select the Bitwarden store and choose **Disconnect**, then **Confirm**. If a different account is already signed in when connecting, use **Disconnect** on the mismatch message and confirm. This signs out that region for all workspaces in this Asura profile. Saved links remain tied to the original account. Add a separate store for the new account.

#### Quick unlock for Bitwarden

On a Mac with Touch ID, open **Credentials → Sources → Unlock** beside Bitwarden. Under **Quick unlock**, select **Touch ID**, then enter the master password and complete any sign-in checks. You can also select Touch ID when connecting a new store. The choice applies only to this store on this Mac.

- **Touch ID** works across Asura restarts on macOS 14 or later with the Secure Enclave and a persistent Asura vault. The setup hint confirms this. Choose **Unlock** and approve with a fingerprint each time you reopen a locked store. There is no 15-minute limit for this option. Asura does not open your vault on startup.
- **Unlock together with Touch ID** appears when two or more visible Bitwarden stores have Touch ID enabled. A single prompt approves the selected set. Each store still needs its own initial sign-in. This cannot unlock PIN-protected stores or approve requests from other desktop apps.
- **PIN** asks for a new 6–12 digit PIN twice. Keep it separate from your other PINs.
- **Keep unlocked** lets Asura check the current site automatically when you open the picker again. Anyone using this unlocked Asura profile during the interval can access the store.
- **Off** is the default. Closing the drawer discards access.

When the selector shows **Quick unlock for 15 minutes**, that option lasts for 15 minutes from the original unlock. This applies to PIN, Keep unlocked and temporary biometric unlock on systems without persistent support. Reopening the drawer does not extend it. Locking the store or the app, quitting Asura or a new master-password unlock ends temporary access. Five wrong PINs clear the PIN. A new master-password unlock for the same account also clears other PIN shortcuts because Asura does not retain PINs.

**Lock** ends current access and keeps persistent Touch ID enabled. To remove it, open **Stores & Entries**, select the store and choose **Turn off Touch ID**. Removing the store deletes that enrollment. Disconnecting a Bitwarden region removes all its enrollments in this profile. If Bitwarden invalidates the session or your enrolled fingerprints change, choose **Use master password** and select Touch ID again. A failed or canceled fingerprint check never grants access.

Bitwarden [excludes the CLI from synchronized unlock](https://bitwarden.com/help/synchronized-unlock/). Asura uses the [official CLI session](https://bitwarden.com/help/cli/) and checks the pinned account and syncs the vault on each new unlock. Asura never saves the master password or PIN. It keeps temporary shortcuts in memory and encrypts PIN sessions with a PIN-derived key. For persistent Touch ID, Asura uses [Apple CryptoKit](https://developer.apple.com/documentation/cryptokit/hpke) to encrypt the session to a [Secure Enclave key](https://developer.apple.com/documentation/cryptokit/secureenclave/p256/keyagreement/privatekey) restricted to the current fingerprint set. Only the protected data and device-bound key representation go into the local credential vault. Access to a running, unlocked process is outside this protection.

For [1Password](https://www.1password.dev/cli/app-integration) and [KeePassXC Browser](https://keepassxc.org/docs/KeePassXC_GettingStarted), configure quick unlock in the desktop app. Direct KeePassXC file access still needs the database passphrase each time the drawer opens.

#### Older links

Older [web vault item links](https://bitwarden.com/help/link-to-an-item/) still offer **Open item in Bitwarden** and manual entry for one use. For self-hosted vaults or unsupported sign-in methods, use **Enter Manually**.

## Find and use a login for the current site

1. Open an HTTPS sign-in page in a local Asura browser panel with a direct network connection. Make the form visible. If there are several forms, select a field in the one you want.
2. Select the **key**. Choose a matching login or unlock its source. **Find Login** reuses the open store and its site matches. In the library, select an external source under **Sources** to reveal **Find Login**.
3. For a connected manager, choose the store, unlock it if prompted, check the displayed origin and choose **Search This Site**. Select a match to review it. A new site match can be used once without creating a saved entry. Choose **Link Login** and **Save** if you want to keep the link. A general **Search** opens the link editor for a new result.
4. Check the account and destination before choosing **Fill**. Asura can fill the username and password together when the account field is empty. If it contains a different username, clear it or select the correct login. On a username-first page, choose **Fill Username**, continue on the site, then reopen the drawer for the password.
5. If the site asks for a code, reopen the drawer and choose **Fill Code**. A code requires separate approval. When more than one action is available, use **Field** to choose one. Asura recognizes a single code field or four to eight one-digit fields when the length matches.

A fill is bound to the reviewed HTTPS host and port. A login saved for `https://accounts.example.com/login` works on other paths at that origin. A different subdomain or port needs a separate match. KeePassXC decides which entries to suggest under its own matching rules. Its replies omit the saved URLs, so check the suggested account carefully.

Asura does not press Submit. A site can read filled values and act on them immediately. After a fill, agents cannot inspect or control that browser surface until you close it.

**No matching form?** Asura looks for visible sign-in fields in the main document and skips detected registration, password-change and payment forms. Complete sign-up on the site yourself. It rejects ambiguous fields, frames, cross-origin submissions and forms that could put named credentials in the URL. Custom controls can go unrecognized. If a page changes during approval, reopen the drawer.

**Other sign-in options** are under **…** beside **Stores & Entries**. Choose **Enter Manually** to supply a field for this use without saving a login. For passkeys, choose **Use a passkey in your default browser**, check the origin and choose **Open**. Asura opens the site root without the original path, query or fragment. Complete sign-in there. Your passkey and the resulting session stay outside Asura.

## Find a login in the library

Choose **Stores & Entries**. In a wide window, the left column shows filters and a **Sources** tree, the middle column lists matching entries, and the right column shows the selected login and where it’s used. In a narrow window, use the filter and **Back** to move between views.

- Choose a source to see its linked or local logins. **All Entries** searches those saved entries and the current unlocked Bitwarden list. Use **Find Login** for a fresh lookup in a connected manager. Press **⌘F** on macOS or **Ctrl+F** on Windows and Linux to search by label, username, host, store or manager.
- Star an entry to keep it in **Favorites**. **In Use** includes logins tied to website origins and PostgreSQL logins linked to connections in this workspace. Select a login and check **Used by** to see its destination.
- When the active panel matches the login, choose **Review…** to return to the compact drawer for approval. You can browse, edit and link logins without filling a form or testing a connection.

## Manage logins and codes

- **Edit** a label, website username or notes. Leave the password blank to keep it. Create a new login to change the destination, store, scope or external item.
- **One-time code** on a local web login accepts a Base32 setup key. Enter the key itself, without a QR image or `otpauth://` URL. The review shows the time remaining. Asura generates six digits every 30 seconds using the [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238.html) HMAC-SHA-1 profile. Leave the key blank when editing to keep it, enter a replacement or choose **Remove one-time code**. Passwords and setup keys are protected separately from the searchable login details.
- **Delete** a login and confirm to remove its local password and setup key or its external link. External items remain in their manager. To remove a named store, first remove its saved Asura links. For a connected Bitwarden store, close and reopen the drawer to clear its temporary list. Select the store in **Stores & Entries** and choose **Remove Store**. Removing a paired KeePassXC store also deletes its local pairing key. To sign out of Bitwarden, use **Disconnect** before removing its store.
- **Version 1 logins** keep their original scope, destination and saved password. Asura groups these entries automatically by manager and source. These groups disappear when their last login is removed. For an older web login without a username, choose **Add Username** and save it to fill both fields together.

## Link a login to a PostgreSQL connection

**PostgreSQL** supports a one-time **Test** for a saved, unmodified, disconnected profile without a stored password or tunnel. Use a single host, username and database, with optional port and `SSL Mode=VerifyFull`. Asura verifies TLS and requires SCRAM-SHA-256. The test leaves the panel disconnected and does not pool the connection or save the supplied password. Extra connection parameters, PostgreSQL environment settings, proxies or workspace isolation can prevent testing.

1. In the saved workspace where you want to use the login, open **Stores & Entries** and choose **Connections…**.
2. Choose the saved PostgreSQL profile. Check the host, port, database and username. Choose a login saved for that exact profile and confirm the link. You can also start from the login with **Link to Connection…**.
3. Open that profile in the database panel and review the linked login before choosing **Test**.

The link remembers a preference only in the current workspace, even when both the login and the profile are global. Each test still requires approval. If a saved profile changes, Asura blocks the stale link. Choose **Unlink…** and confirm before linking again. Unlinking keeps the login and the database profile.

## Other panels and privacy

**Terminal and Files** continue to use their connection settings and existing SSH agent support. The drawer never pastes a password into a terminal.

Select a source and choose **Lock Store** to hide its entries and linked items. This cancels pending approvals across windows. Other unlocked stores remain available. Select the locked source and choose **Unlock** to see its entries again.

**Lock All** closes the credential drawers for this profile and cancels pending use. Select **Unlock** to reopen them, with biometric verification where available. External password managers keep their own lock state. Escape closes the drawer and clears the form. It also closes after three minutes of inactivity. Switching workspace, tab or panel, locking Asura or losing access to the target invalidates a pending request. Already sent values cannot be recalled.

Workspace scope controls visibility within Asura. It does not synchronize credentials, share them with a team or restrict independent access to a manager from the host.

### What a search shares

The picker and **Search This Site** use the current HTTPS origin without the page path or query. A temporary result is valid only for the live request, workspace and unlocked store. On approval, Asura requests the chosen field again. Bitwarden also checks the signed-in account, item ID, website and access restrictions. KeePassXC Browser checks the paired database, association and entry ID against a fresh lookup.

The [KeePassXC reply](https://github.com/keepassxreboot/keepassxc/blob/2.8.0/src/browser/BrowserService.cpp#L1188-L1202) and Bitwarden CLI search results can contain passwords or codes for several matches. Asura shows only login summaries and clears the response buffers. Bitwarden search terms and site origins are command-line arguments visible to local process inspection. The master password and temporary session pass through the dedicated CLI process environment. Asura does not save a manager's master password.

## Tool locations

Install official standalone tools for your platform and verify the vendor signature or published checksum. Asura checks known locations and file permissions. It does not search your shell's `PATH` or run npm shims. The CLI tools are `op`, `bw` and `keepassxc-cli`. KeePassXC Browser needs `keepassxc-proxy` and a loadable [libsodium](https://doc.libsodium.org/installation) shared library.

| Platform | Supported locations |
| --- | --- |
| macOS | Install KeePassXC in `/Applications`. Asura checks `/usr/local/bin` and `/opt/homebrew/bin` for `op` and `bw`, plus `/usr/bin` for `bw`. It also recognizes `op`, `bw` and `KeePassXC.app` in `~/Library/Application Support/Asura/Tools`. For libsodium, use the app's Frameworks directory or the Homebrew library directory. |
| Windows | Under Program Files, use `1Password CLI\op.exe`, `Bitwarden CLI\bw.exe` or `Bitwarden\bw.exe`. KeePassXC tools and `libsodium.dll` belong in `KeePassXC`. |
| Linux | Use `/usr/bin` or `/usr/local/bin`. Browser pairing looks for `libsodium.so.26` or `libsodium.so.23` in `/usr/lib`, `/usr/lib64` or the x86-64 or ARM64 GNU multiarch library directory. |

## Implementation references

Asura's [form detector](../src/Asura.Browser/Assets/CredentialForms.js) runs in the embedded browser. Open-source references include [KeePassXC-Browser’s field pairing and code detection](https://github.com/keepassxreboot/keepassxc-browser/blob/5edba08b02333664b4282f2230d01b7a5316f23b/keepassxc-browser/content/fields.js#L14-L68) and [Bitwarden’s login form detection](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/browser/src/autofill/services/autofill.service.ts#L351-L426).

Only KeePassXC Browser speaks the extension's native messaging protocol here. Asura uses the official CLIs for 1Password and Bitwarden. Bitwarden’s [CLI](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/cli/src/service-container/service-container.ts#L642) and [browser extension](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/browser/src/background/main.background.ts#L952) share the same master-password unlock service. The [workspace study](research/credential-workspace.md) also explores features outside this build.
