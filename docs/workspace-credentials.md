# Workspace credentials

Use the **key** beside the network indicator in the upper right of a workspace. The drawer shows the destination, then matching entries and other saved logins. Search by label, host or manager. Selecting an entry opens a review. It never sends anything on its own.

## Add a login

1. Choose **Add**. Check **Available in**. A saved workspace defaults to its own store. **Global** makes this login available throughout the local Asura profile. A window without a saved workspace identity can only create global entries.
2. Enter a label that distinguishes this account. On an HTTPS page or eligible database panel, Asura supplies the destination. Elsewhere, enter an HTTPS address. Only its origin is retained, including a nondefault port.
3. Select a password manager and enter the details below. Choose **Save**. The saved link always asks for a new approval before use.

| Manager | What to enter | What happens on use |
| --- | --- | --- |
| System store or Asura passphrase vault | A password | Asura reads its own entry, with a biometric check on supported machines. Other apps’ keychain entries are never listed. |
| KeePassXC | A trusted local KDBX file and exact group/entry path | The KeePassXC CLI opens the selected file with the password you supply for this request. It returns a single password or current code. Review the file and path every time. A different entry can later occupy the same path. Key files and hardware challenge-response are unsupported. |
| 1Password | Account ID, then vault ID and item ID separated by a slash | The 1Password CLI uses desktop authorization to read the password or request the current code. Use 26-character IDs. The desktop app alone is insufficient. |
| Bitwarden | A [web vault item link](https://bitwarden.com/help/link-to-an-item/) | Choose **Open item in Bitwarden** and sign in there. Enter just the password or current code in Asura for this operation. Asura never requests a Bitwarden session. |

Bitwarden links support the US and EU web vaults. Use the form `https://vault.bitwarden.com/#/vault?itemId=<uuid>` or the corresponding `.eu` link. The explicit view action is accepted. Asura reconstructs the link from the approved host and the item ID. For self-hosted vaults and other managers, choose **Bitwarden or another manager** in a compatible panel for manual one-time use.

Asura checks known local CLI installation paths. Unavailable tools leave the saved reference intact. For the desktop credentials drawer on macOS, KeePassXC belongs in Applications and the 1Password CLI belongs in its standard system or Homebrew location. No vault export, master password or OTP seed is saved by the external manager integrations.

## Use a credential

**Browser** · Open a local browser panel over a direct connection. Focus a password field or an input marked for a one-time code on the HTTPS page. Choose the key in the browser or workspace toolbar. Review the exact site, entry and field. **Fill once** writes to that field only. The site can read its value. Submit the form yourself. Request a fresh code for each attempt. A filled browser surface becomes unavailable to agent inspection and control until closed. Hidden fields, cross-origin form destinations, frames, new-password fields and navigated documents fail closed.

**Passkeys** · Choose **Use a passkey in your default browser**, review the origin, then choose **Open**. This opens the site root without the current path, redirect parameters or tokens. Choose the site’s passkey sign-in there. The browser and authenticator handle the ceremony. That session stays in the external browser.

**PostgreSQL** · Choose a saved, unmodified and disconnected PostgreSQL connection without a stored password or tunnel. Use a single host, username and database, with an optional port and SSL Mode=VerifyFull. Choose the key on the password prompt or in the workspace toolbar, then review **Test**. Asura attempts one connection using verified TLS and SCRAM-SHA-256, without pooling or saving the password. The panel stays disconnected. Proxy routes, isolated workspaces, ambient PostgreSQL settings and extra connection parameters can make this action unavailable.

**Terminal and Files** · Continue to use saved connection authentication and existing SSH agent support. The drawer never pastes a password into a terminal. Security & Secrets opens the existing credential settings.

## Scope, removal and privacy

- Each registration has an immutable scope and destination. The most specific matching workspace entries appear first. Use a new entry to change a destination or scope. Deleting an external link leaves the manager’s item intact. Deleting an Asura password removes the password as well.
- The drawer closes after three minutes. Escape clears the form. A workspace or panel switch, application lock or loss of authority invalidates pending use. Already dispatched actions cannot be recalled.
- Asura keeps registration metadata and passwords in separate protected namespaces. The local labels and references are specific to this device profile. This is an Asura visibility boundary. A host shell or a user with independent manager access may have wider access.
- The [earlier design study](research/credential-workspace.md) includes simulated features outside this implementation, including full vault browsing, live SSH and file links, and an embedded passkey prompt.
