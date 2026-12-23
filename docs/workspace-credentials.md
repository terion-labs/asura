# Workspace credentials

Select the **key** between the network indicator and the agent button in the upper-right workspace toolbar. You can also open the drawer with the key in a browser panel or an eligible PostgreSQL password prompt.

The compact drawer shows logins for the active site or database, with workspace matches before global ones and favorites first in each group. Select a login to review the account and destination. Only the final **Fill** or **Test** action sends a value. If the drawer is unavailable, unlock Asura and wait for any active agent task to finish.

## Find a login in the library

Choose **Stores & Entries**. In a wide window, the left column shows filters and a **Sources** tree, the middle column lists matching entries, and the right column shows the selected login and where it’s used. In a narrow window, use the filter and **Back** to move between views.

- Choose a source to browse one store, or **All Entries** to search across unlocked stores. Press **⌘F** on macOS or **Ctrl+F** on Windows and Linux to search by label, username, host, store or manager.
- Star an entry to keep it in **Favorites**. **In Use** includes logins tied to website origins and PostgreSQL logins linked to connections in this workspace. Select a login and check **Used by** to see its destination.
- When the active panel matches the login, choose **Review…** to return to the compact drawer for approval. You can browse, edit and link logins without filling a form or testing a connection.

## Sign in on the web

1. Open the HTTPS sign-in page in a local Asura browser panel using a direct network connection. Make the form visible. If there are several sign-in forms, select a field in the one you want before opening the drawer.
2. Select the key, choose a login and check the site. Matching requires the same HTTPS host and port. For example, a login saved for `https://accounts.example.com/login` works on other paths at that origin, but a subdomain or a different port needs its own login.
3. Choose **Fill**. Asura can fill the saved username and password together when the account field is empty. If that field contains a different username, clear it or choose the correct login. On a username-first page, choose **Fill Username**, continue on the site, then reopen the drawer for the password.
4. If the site requests a code, open the drawer again and choose **Fill Code**. When several actions are available, use **Field** to choose one. A code requires its own approval. For codes generated locally, the review shows how many seconds remain before the code changes. Asura can fill a single code input or a group of four to eight one-digit inputs when the code length matches.

Asura does not press Submit. The site can read filled values and act on them immediately. Once Asura sends a fill, that browser surface is unavailable for agent inspection and control until you close it.

**No matching form?** Asura checks visible inputs, labels, autocomplete hints and form context in the main document. It avoids ambiguous logins, password changes, registration and payment forms. It rejects cross-origin form actions, submissions that could put named fields in the URL, and fields inside frames. Custom controls and unfamiliar labels can go unrecognized. If a page changes during approval, reopen the drawer to review the new form.

**Other ways to sign in** are under the **…** button beside **Stores & Entries**. Choose **Enter Manually** to supply a field for this use without saving a login. For passkeys, choose **Use a passkey in your default browser**, check the origin and choose **Open**. Asura opens the site root without the original path, query or fragment. Complete sign-in there. Your passkey and the resulting session stay outside Asura.

## Add a store and a login

A store groups logins from one source. Open **Stores & Entries** to add a store or login.

1. Choose **Add Store**, select a password manager and give the store a distinctive name. Under **Available in**, the current saved workspace is the default. **Global** makes the store available to every workspace in this local Asura profile. Without a saved workspace, only Global is available.
2. Enter the source details below and choose **Save**. Select the store, then choose **New Login**, **Link Login** or the **+** beside Search. For a first local login, you can go straight to **New Login** and choose the scope there.
3. Check the destination and provide a label, an optional username and notes. For a website, Asura keeps only the HTTPS origin. For PostgreSQL, the selected profile supplies the destination and username. Choose **Save**.

| Manager | Store setup | Login setup and use |
| --- | --- | --- |
| Local storage | Choose Keychain on macOS, Credential Manager on Windows, Secret Service on Linux, or the local vault for a passphrase-protected profile. | Enter a password. Asura reads only its own entries and asks for biometric verification where available. |
| KeePassXC | Choose a trusted local `.kdbx` file. | Enter the exact group and entry path, such as `Work/Reporting`. Review the file and path each time, since a different entry can occupy the same path. Supply the database passphrase for each password or code request. Key files and hardware challenges are unsupported. |
| 1Password | Enter the account ID and enable [desktop authorization for the CLI](https://www.1password.dev/cli/app-integration). | Enter `vaultID/itemID`. All three IDs must be 26 letters or digits each. The CLI reads the password or requests a current code. |
| Bitwarden | Name the store and choose its scope. | Paste the [web vault item link](https://bitwarden.com/help/link-to-an-item/). Choose **Open item in Bitwarden**, sign in there, then supply just the password or current code in Asura for this use. |

KeePassXC and 1Password require their command-line tools in standard installation locations. On macOS, put KeePassXC in Applications and install the 1Password CLI in its standard system or Homebrew location. Asura stores links to selected entries and the usernames you supply. It does not import a manager’s vault or save its master password.

Bitwarden supports `https://vault.bitwarden.com/#/vault?itemId=<uuid>` and the corresponding `.eu` link. The link may end in `&action=view`. Asura rebuilds the link from the supported host and item ID. For self-hosted vaults or another manager, use **Enter Manually**.

## Manage logins and codes

- **Edit** a label, website username or notes. Leave the password blank to keep it. Create a new login to change the destination, store, scope or external item.
- **One-time code** on a local web login accepts a Base32 setup key. Enter the key itself, without a QR image or `otpauth://` URL. Asura generates six digits every 30 seconds using the [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238.html) HMAC-SHA-1 profile. Leave the key blank when editing to keep it, enter a replacement or choose **Remove one-time code**. Passwords and setup keys are protected separately from the searchable login details.
- **Delete** a login and confirm to remove its local password and setup key or its external link. External items remain in their manager. Select an empty named store in **Stores & Entries** and choose **Remove Store**.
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

## Implementation references

Asura’s [form detector](../src/Asura.Browser/Assets/CredentialForms.js) runs in the embedded browser. Open-source references include [KeePassXC-Browser’s field pairing and code detection](https://github.com/keepassxreboot/keepassxc-browser/blob/5edba08b02333664b4282f2230d01b7a5316f23b/keepassxc-browser/content/fields.js#L14-L68) and [Bitwarden’s login form detection](https://github.com/bitwarden/clients/blob/ea437a3f39b3677fc1cf3f5fec6b974b867cb09e/apps/browser/src/autofill/services/autofill.service.ts#L351-L426). The [earlier workspace study](research/credential-workspace.md) also explores features outside this build.
