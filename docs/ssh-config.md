# Review a local SSH config

In the connection editor, choose SSH or Git over SSH. When using Git, choose
manual entry if the editor references a saved connection. Select **Choose SSH
Config…** and pick a file such as `~/.ssh/config`.

Choose an alias and check the displayed username, destination and port. Review
the list of skipped options before selecting **Apply**. This fills the endpoint
fields in the draft. A blank connection name takes the alias. A name you type
is preserved. If the host, port or username changes, select the desired
credential again. The vault and host key policy stay unchanged.

**Refresh** rereads the selected file while the editor is open. Review the
result and select **Apply** again to update the draft. Saved connections keep
the reviewed values. They have no background link to the file.

## Which entries are available

- The picker reads one UTF-8 file up to 1 MiB with at most 1,024 host patterns.
  Literal `Host` names become choices. Wildcards and exclusions affect which
  defaults apply. The first matching `HostName`, `User` and `Port` each win.
  Missing values default to the alias, the local username and port 22.
- Only direct destinations are supported. A proxy or jump, a command, a
  forwarding rule, a second destination rewrite, or a dynamic host, username
  or port can make an entry unavailable. For configurations with `Include` or
  `Match`, use manual entry. These directives can change other aliases too.
- Discovery reads data only. It never launches SSH, executes commands, follows
  includes, opens identity files, contacts a target or changes trusted keys.
  The picker omits extra options and shows recognized skipped directive names
  without their values. Actual connections continue to use the selected
  authentication method, host key policy and the normal SSH runtime.
