# Workspace credentials

The **Logins** drawer keeps the logins you save in Asura and finds the ones in your password manager. Select the **key** in the upper-right workspace toolbar, between the network indicator and the agent button. The key in a browser panel, **Logins for this site**, or an eligible PostgreSQL password prompt opens the same drawer. While an agent is running or Asura is locked, the drawer says what it waits for. It opens your logins when that ends, unless you switch to another panel or three minutes pass first.

The picker shows logins for the active destination, with this workspace’s logins before those available in all workspaces, and favorites first in each group. **For this site** combines saved logins with live matches from unlocked password managers. With nothing set up yet, choose **[Connect Password Manager…](#connect-a-password-manager)** or **New Login…**.

## Unlock from the picker

**Password managers** lists the ones connected for the current workspace and for all workspaces. Each row shows the name and access state. Asura’s own logins appear there only while they are locked. **Unlocks when used** means a password manager has logins in Asura but is not open yet. Asura asks you to unlock it when you use one of them.

- Choose **Unlock** next to Bitwarden. Enter the master password in the row or use an active quick unlock. The picker searches for the displayed HTTPS site and offers matches immediately, including logins you have never added to Asura. An empty search and a failed unlock have different messages.
- For 1Password and the KeePassXC app, **Not checked yet** means Asura hasn’t asked the desktop app about this site. Choose **Find Logins** to ask. The app can ask for approval again. The KeePassXC app needs an open site.
- For a KeePassXC file, unlock with the database passphrase. A file doesn’t say which site a login belongs to, so Asura lists the file’s logins, or says it has none, unless one is already saved for this site.
- **Lock** ends access to that password manager in Asura. The others stay available. A manual lock clears the temporary PIN or **Keep Unlocked** choice. Touch ID stays configured and requires a fresh fingerprint. Unlocking it again can require local approval before the manager’s own sign-in step.

## Connect a password manager

Choose **Connect Password Manager…** in an empty picker, in the **…** menu or in **Manage Logins**. Pick one from the list, which shows what each needs and whether its tools are installed. The name is filled in and you can change it. **Available in** starts with the current saved workspace. **All workspaces** covers every workspace of this local Asura profile and is the only choice without a saved workspace. Each login is available where its password manager is. **Back** returns to the list.

Create your account or database in the password manager first. **Connect** lets Asura use what is already there. If a tool is missing, choose **How to Install** to open its instructions, then **Check Again** after installation. The same link appears wherever a missing tool stops you. See [tool locations](#tool-locations) below.

### Logins kept by Asura

Asura keeps its own logins in Keychain on macOS, Credential Manager on Windows, Secret Service on Linux or the local vault of a passphrase-protected profile. There’s nothing to set up. Choose **New Login…** and choose under **Available in** where your first one is available. To keep separate sets, choose the same name at the end of the **Connect Password Manager…** list, give the set a name and choose **Save**.

Enter a title, the HTTPS site, a username if available, the password and any notes. Choose **Save**. For a database login, the selected PostgreSQL profile supplies the destination and username. Asura reads its own logins only and requests biometric approval where available.

### KeePassXC app

Open and unlock the database in [KeePassXC](https://keepassxc.org/download/). In its settings, enable [Browser Integration](https://keepassxc.org/docs/KeePassXC_UserGuide#_browser_integration). In Asura, choose **KeePassXC app**, then **Connect**. Approve the pairing in KeePassXC and give it a recognizable name. Asura protects the pairing key separately from saved login details.

Keep KeePassXC running with the paired database active. It offers **Find for This Site** for the open HTTPS page. It can’t search the whole database or look up PostgreSQL logins. Asura uses the [KeePassXC-Browser protocol](https://github.com/keepassxreboot/keepassxc-browser/blob/5edba08b02333664b4282f2230d01b7a5316f23b/keepassxc-protocol.md) through the official native proxy. You don't need a browser extension inside Asura.

### KeePassXC file

Choose **KeePassXC file**, a trusted local `.kdbx` file and its database passphrase, then **Connect**. Asura never changes the file. It lists each login by its location in the database. **Search** filters those locations. Select one, enter the username and destination, then save the login. Check **Location in KeePassXC** each time, since a different login can take the same place. Asura leaves out logins that share a location.

Asura can reuse the passphrase for that file while the drawer stays open. It supports password-protected databases up to 128 MiB. Key files, hardware challenges and site searches are unavailable for a file.

### 1Password

[Set up your account](https://support.1password.com/explore/get-started/) in the desktop app and enable [desktop authorization for 1Password CLI](https://www.1password.dev/cli/app-integration). In Asura, choose **1Password**, then **Find Accounts**, select the account and choose **Connect**. Approve the desktop prompts.

Asura uses the official CLI to list [accounts](https://www.1password.dev/cli/reference/management-commands/account) and [login summaries](https://www.1password.dev/cli/reference/management-commands/item). It filters those summaries locally by title, username or site. A login you add remembers its 1Password account and item. You don't need to type them. The CLI requests the selected password or current code at approval time.

### Bitwarden

1. Use an existing account or [create one with Bitwarden](https://bitwarden.com/help/create-bitwarden-account/). Choose the correct region, `https://vault.bitwarden.com` or `https://vault.bitwarden.eu`.
2. Enter the account email and master password, then choose **Connect**. If the [Bitwarden CLI](https://bitwarden.com/help/cli/) requests an authenticator or email code, the form changes to a verification step showing the account. Enter the six to eight digits and choose **Sign In** or press Return. **Cancel** returns to sign-in. Other challenges, including API keys, security keys and method selection, are unsupported.
3. Asura opens the list of eligible Bitwarden logins in the middle column. Search by title, username or website. **Refresh logins** syncs with Bitwarden and reloads the list. Asura leaves out deleted logins, those that ask for your master password again, those whose password you can’t view and those without a password or code.
4. Select a login to see the account, website and whether it has a one-time code. On a matching HTTPS page, **Fill…** rechecks the current site before offering a fill. Choose **Add to Logins** only if you want to keep the login in Asura. It takes one step when nothing has to be typed. An added login appears once in the list.
5. After closing the drawer, choose **Unlock** beside Bitwarden in the picker or open **Manage Logins** to see all its logins. You can set up quick unlock here or during sign-in. Logins you added to Asura are still listed while it is locked.

The official CLI returns full items for listing. Asura reads the summaries, clears the response buffer and keeps the list in memory for the current drawer while Bitwarden is unlocked. The list accepts up to 32 MiB of JSON. If listing fails, use **Find Login…** for a narrower search. Quick searches return up to 100 results.

Asura maintains a separate encrypted CLI profile for each hosted region. All workspaces in this Asura profile share **one signed-in account per region**. Closing the drawer clears the list and the current approval. By default, the next visit requires the master password.

Each connection stays tied to its original region and account. To switch accounts, select Bitwarden in **Manage Logins**, choose **Sign Out of Bitwarden…** in the **…** menu and confirm. If a different account is already signed in when connecting, choose **Sign Out of Bitwarden…** beside the mismatch message and confirm. This signs out that region for all workspaces in this Asura profile. Saved logins remain tied to the original account. Connect the new account separately.

#### Quick unlock for Bitwarden

On a Mac with Touch ID, open **Logins** and choose **Unlock** beside Bitwarden. Under **Quick unlock**, choose **Touch ID**, then enter the master password and complete any sign-in checks. You can also select Touch ID when connecting Bitwarden. The choice applies only to this connection on this Mac. The line under the selector says how long each option lasts, what unlocks it and where access is kept.

- **Touch ID** works across Asura restarts on macOS 14 or later with the Secure Enclave, unless this Asura profile keeps nothing after you quit. The line under the selector confirms it. Choose **Unlock** and approve with a fingerprint each time you reopen it. There is no 15-minute limit for this option. Asura does not unlock Bitwarden on startup.
- **Unlock All with Touch ID** appears when two or more visible Bitwarden accounts have Touch ID enabled. A single prompt approves the selected set. Each account still needs its own initial sign-in. This cannot unlock PIN-protected accounts or approve requests from other desktop apps.
- **PIN** asks twice for a new PIN of 6 to 12 digits. Keep it separate from your other PINs.
- **Keep Unlocked** lets Asura check the current site automatically when you open the picker again. Anyone using this unlocked Asura profile during the interval can use those logins.
- **Off** is the default. Closing the drawer discards access.

When the line under the selector says 15 minutes, that option lasts for 15 minutes from the original unlock. This applies to PIN, Keep Unlocked and temporary biometric unlock on systems without persistent support. Reopening the drawer does not extend it. Choosing **Use Master Password**, locking Bitwarden or the app, quitting Asura or a new master-password unlock ends temporary access. Five wrong PINs clear the PIN. A new master-password unlock for the same account also clears other PIN shortcuts because Asura does not retain PINs.

**Lock** ends current access and keeps persistent Touch ID enabled. To remove it, open **Manage Logins**, select Bitwarden and choose **Turn Off Touch ID** in the **…** menu. Removing Bitwarden from Asura deletes that enrollment. Signing out of a Bitwarden region removes all its enrollments in this profile. If Bitwarden invalidates the session or your enrolled fingerprints change, choose **Use Master Password** and select Touch ID again. A failed or canceled fingerprint check never grants access.

Bitwarden [excludes the CLI from synchronized unlock](https://bitwarden.com/help/synchronized-unlock/). Asura uses the [official CLI session](https://bitwarden.com/help/cli/) and checks the pinned account and syncs it on each new unlock. Asura never saves the master password or PIN. It keeps temporary shortcuts in memory and encrypts PIN sessions with a PIN-derived key. For persistent Touch ID, Asura uses [Apple CryptoKit](https://developer.apple.com/documentation/cryptokit/hpke) to encrypt the session to a [Secure Enclave key](https://developer.apple.com/documentation/cryptokit/secureenclave/p256/keyagreement/privatekey) restricted to the current fingerprint set. Only the protected data and device-bound key representation go where Asura keeps its own logins. Access to a running, unlocked process is outside this protection.

For [1Password](https://www.1password.dev/cli/app-integration) and the [KeePassXC app](https://keepassxc.org/docs/KeePassXC_GettingStarted), configure quick unlock in the desktop app. A KeePassXC file still needs the database passphrase each time the drawer opens.

#### Older links

Older [web vault item links](https://bitwarden.com/help/link-to-an-item/) still offer **Open in Bitwarden** and manual entry for one use. For self-hosted vaults or unsupported sign-in methods, use **Enter Manually**.

## Find and use a login for the current site

1. Open an HTTPS sign-in page in a local Asura browser panel with a direct network connection. Make the form visible. If there are several forms, select a field in the one you want.
2. Select the **key**. Choose a matching login or unlock its password manager. **Find Login…** reuses an open password manager and its site matches. In **Manage Logins**, select a password manager to reveal **Find Login…**.
3. For a connected manager, choose it, unlock it if prompted, check the displayed origin and choose **Find for This Site**. Select a match to review it. A new site match can be used once without saving it. Choose **Add to Logins** if you want to keep it. A result of a general **Search** that belongs to the open site goes to the same review. Any other new result opens a form to add it.
4. The review asks **Fill on** the site you are on, shows its full address and lists what will be filled. Passwords and codes stay masked. Check the account and destination before choosing **Fill Login**. Asura can fill the username and password together when the account field is empty. If it contains a different username, clear it or select the correct login. On a username-first page, choose **Fill Username**, continue on the site, then choose **Fill Login**. The drawer stays open for this second approval. If the page moves to a new address, the drawer closes and you open it again. If Asura finds no field to fill, click the field on the page and choose **Check Again**.
5. If the login has a one-time code, the review stays open after the password. When the site asks for the code, choose **Fill Code**. If the drawer closed in the meantime, reopen it. A code requires separate approval. When a fill is the last one, the drawer closes and the browser panel says that the login was filled. When more than one action is available, use **What to fill** to choose one. Asura recognizes a single code field or four to eight one-digit fields when the length matches.

A fill is bound to the reviewed HTTPS host and port. A login saved for `https://accounts.example.com/login` works on other paths at that origin. A different subdomain or port needs a separate match. KeePassXC decides which logins to suggest under its own matching rules. Its replies omit the saved URLs, so the review adds a caution. Check the suggested account carefully.

Asura does not press Submit. A site can read filled values and act on them immediately. After a fill, agents cannot inspect or control that browser surface until you close it.

**No matching form?** Asura looks for visible sign-in fields in the main document and skips detected registration, password-change and payment forms. Complete sign-up on the site yourself. It rejects ambiguous fields, frames, cross-origin submissions and forms that could put named credentials in the URL. Custom controls can go unrecognized. If a page changes during approval, reopen the drawer.

**Other sign-in options** are under **…** beside **Manage Logins**. Choose **Enter Manually…** to supply a field for this use without saving a login. For passkeys, choose **Use a Passkey in Your Browser…**, check the site and choose **Open Browser**. Asura opens the site root without the original path, query or fragment. Complete sign-in there. Your passkey and the resulting session stay outside Asura.

## Browse your logins

Choose **Manage Logins**. In a wide window, the left column shows filters and **Password managers**, the middle column lists matching logins, and the right column shows the selected login and where it’s used. In a narrow window, use the filter and **Back** to move between views. There, the **…** menu holds **Connections…** and **Lock All**, with **Add to Favorites** while a login is open and **Connect Password Manager…** while none is. In a wide window, choose **+** beside **Password managers** to connect one.

- Choose a password manager to see its logins in Asura. **All Logins** searches the saved logins and the current unlocked Bitwarden list. Use **Find Login…** for a fresh lookup in a connected manager. Press **⌘F** on macOS or **Ctrl+F** on Windows and Linux to search by title, username, host or password manager.
- Star a login to keep it in **Favorites**. **In Use** includes logins tied to website origins and PostgreSQL logins used with connections in this workspace. Select a login to see where it is used: **Fills on** for a website, or the connections under **Used by**.
- When the active panel matches the login, choose **Fill…** or **Test…** to go to the compact drawer for approval. You can browse and edit logins without filling a form or testing a connection.

## Manage logins and codes

- Choose **Edit…** to change a title, website username or notes. Leave the password blank to keep it. Create a new login to change the destination, the password manager or the saved login it points to.
- **One-time code** on a local web login accepts a Base32 **Setup key**. Enter the key itself, without a QR image or `otpauth://` URL. The review shows the time remaining. Asura generates six digits every 30 seconds using the [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238.html) HMAC-SHA-1 profile. Leave the key blank when editing to keep it, enter a replacement or choose **Remove one-time code**. Passwords and setup keys are protected separately from the searchable login details.
- **Delete Login…** destroys the password and setup key that Asura keeps. For a login from a password manager, **Remove from Asura…** removes it from Asura only and it stays in the password manager. Both ask you to confirm.
- The **…** menu of a password manager has **Show Details**, with its status, where it is available and how many logins it has in Asura, and **Remove from Asura…**. That stays unavailable, with the reason, until you remove its logins. Removing a paired KeePassXC also deletes its local pairing key. To sign out of Bitwarden, use **Sign Out of Bitwarden…** before removing it.
- **Version 1 logins** keep their original availability, destination and saved password. Asura groups them automatically by password manager. These groups disappear when their last login is removed. For an older web login without a username, choose **Add Username…** and save it to fill both fields together.

## Use a login with a PostgreSQL connection

**PostgreSQL** supports a one-time **Test Connection** for a saved, unmodified, disconnected profile without a stored password or tunnel. Use a single host, username and database, with optional port and `SSL Mode=VerifyFull`. Asura verifies TLS and requires SCRAM-SHA-256. The test leaves the panel disconnected and does not pool the connection or save the supplied password. Extra connection parameters, PostgreSQL environment settings, proxies or workspace isolation can prevent testing.

1. In the saved workspace where you want to use the login, open **Manage Logins** and choose **Connections…**.
2. Choose the saved PostgreSQL profile. Check the host, port, database and username. Choose a login saved for that exact profile and confirm. You can also start from the login with **Use with Connection…**.
3. Open that profile in the database panel and review the login before choosing **Test Connection**.

Asura remembers this only in the current workspace, even when both the login and the profile are available in all workspaces. Each test still requires approval. If a saved profile changes, Asura stops using the login with it. Choose **Stop Using…** and confirm before choosing it again. This keeps the login and the database profile.

## Other panels and privacy

**Terminal and Files** continue to use their connection settings and existing SSH agent support. The drawer never pastes a password into a terminal.

In **Manage Logins**, select a password manager and choose **Lock** to end its access. Locking Asura’s own logins also hides them. This cancels pending approvals across windows. Other unlocked password managers remain available. Select it and choose **Unlock** to open it again.

**Lock All** closes the login drawers for this profile and cancels pending use. Select **Unlock** to reopen them, with biometric verification where available. External password managers keep their own lock state. Escape goes back one step: it closes a menu, cancels a confirmation, leaves a form, clears a search, then closes the drawer. If you typed something in a form, Asura asks before discarding it. The drawer closes and clears its forms after three minutes of inactivity. Thirty seconds before that, choose **Stay Open** to keep working. While Asura waits for a password manager, choose **Cancel** to stop. That wait can keep the drawer open past the limit, by two minutes at most. Switching workspace, tab or panel, locking Asura or losing access to the target invalidates a pending request. Already sent values cannot be recalled.

**Available in** controls where a login shows up in Asura. It does not synchronize credentials, share them with a team or restrict independent access to a manager from the host.

### What a search shares

The picker and **Find for This Site** use the current HTTPS origin without the page path or query. A temporary result is valid only for the live request, workspace and unlocked password manager. On approval, Asura requests the chosen field again. Bitwarden also checks the signed-in account, item ID, website and access restrictions. The KeePassXC app’s logins are checked against a fresh lookup in the paired database.

The [KeePassXC reply](https://github.com/keepassxreboot/keepassxc/blob/2.8.0/src/browser/BrowserService.cpp#L1188-L1202) and Bitwarden CLI search results can contain passwords or codes for several matches. Asura shows only login summaries and clears the response buffers. Bitwarden search terms and site origins are command-line arguments visible to local process inspection. The master password and temporary session pass through the dedicated CLI process environment. Asura does not save a manager's master password.

## Tool locations

Install official standalone tools for your platform and verify the vendor signature or published checksum. Asura checks known locations and file permissions. It refuses a file that other users can change. It does not search your shell's `PATH` or run npm shims. The CLI tools are `op`, `bw` and `keepassxc-cli`. Connecting the KeePassXC app needs `keepassxc-proxy` and a loadable [libsodium](https://doc.libsodium.org/installation) shared library.

| Platform | Supported locations |
| --- | --- |
| macOS | Install KeePassXC in `/Applications`. Install `op` with the 1Password package, which puts it in `/usr/local/bin`, or with the `1password-cli` Homebrew cask. Download the standalone `bw` from Bitwarden and put it in `~/Library/Application Support/Asura/Tools`. The `bw` that Homebrew installs is a link, which Asura refuses. The Tools folder also works for `op` and `KeePassXC.app`. For libsodium, use the app's Frameworks directory or the Homebrew library directory. |
| Windows | Under Program Files, use `1Password CLI\op.exe`, `Bitwarden CLI\bw.exe` or `Bitwarden\bw.exe`. KeePassXC tools and `libsodium.dll` belong in `KeePassXC`. |
| Linux | Use `/usr/bin` or `/usr/local/bin`. Asura refuses a tool that is a link, so put the standalone `bw` itself in `/usr/local/bin`. Browser pairing looks for `libsodium.so.26` or `libsodium.so.23` in `/usr/lib`, `/usr/lib64` or the x86-64 or ARM64 GNU multiarch library directory. |

## Implementation references

Asura's [form detector](../src/Asura.Browser/Assets/CredentialForms.js) runs in the embedded browser. Open-source references include [KeePassXC-Browser’s field pairing and code detection](https://github.com/keepassxreboot/keepassxc-browser/blob/5edba08b02333664b4282f2230d01b7a5316f23b/keepassxc-browser/content/fields.js#L14-L68) and [Bitwarden’s login form detection](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/browser/src/autofill/services/autofill.service.ts#L351-L426).

Only the KeePassXC app connection speaks the extension's native messaging protocol here. Asura uses the official CLIs for 1Password and Bitwarden. Bitwarden’s [CLI](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/cli/src/service-container/service-container.ts#L642) and [browser extension](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/browser/src/background/main.background.ts#L952) share the same master-password unlock service. The [workspace study](research/credential-workspace.md) also explores features outside this build.
