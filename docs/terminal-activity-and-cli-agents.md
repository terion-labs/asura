# Terminal activity and CLI agents

When a job needs attention, follow its indicator from the workspace tile to the tab and panel. A collapsed panel or background workspace continues to report activity. Overflow menus and the workspace switcher carry the same information. Quick Terminal shows activity on its own tabs.

## Read the indicators

| Mark | Meaning |
| --- | --- |
| Amber question mark | A program is waiting for input, permission or authentication. |
| Red exclamation mark | A failure is waiting to be seen. |
| Blue ring | A job is running. A partial ring shows reported progress. An animated ring indicates work of unknown duration. A shell command with no further status gets a steady ring. |
| Pause | A program has paused progress. |
| Green check | A completed result is waiting to be seen. |
| Subtle circle | The terminal has produced sustained plain text recently. |
| No mark | There is no activity to display. An idle agent can still be open. |

The table gives the display priority. A blocked child takes precedence over a running parent. The accessible description and tooltip include counts for the other states. A terminal contributes at most once to each count. Percentages are shown only for a single job. Running marks wait 400 ms to avoid flashes from short commands.

Focusing the exact panel in a visible, focused window acknowledges its results. A sibling split, a collapsed panel or another tab keeps its own unseen marks. Acknowledging a result leaves requests for input in place until the program changes or clears them. Activity, unread notifications and the safeguards for closing a session are independent.

SQL queries, Git operations, file transfers with a known panel owner and built-in agent work also contribute activity. Connection health checks and periodic refreshes do not count as user work. The built-in agent chat keeps its own controls.

## Find an agent

Click the terminal icon above Settings on the workspace rail to toggle **CLI Agents**. When the rail is hidden, look beside Settings in the title bar. You can also use the View menu, the command palette, **Control+Shift+Command+A** on the default macOS keymap or **Control+B**, then **A** on the prefix keymap.

With vertical tabs, CLI Agents sits below the tabs on the same side of the window. Drag the divider to give either list more room. With horizontal or hidden tabs, CLI Agents uses the full height of the sidebar on the workspace rail's side.

The list covers all open workspaces in this window. Each row shows the session name, status and time in the current state. Expand it to see the provider, workspace path, progress, requests, messages and nested tasks.

- Search by name, path or provider. Group by workspace or priority and filter for input requests, running work, unseen results or idle sessions.
- Expand a row to pin it, mute alerts or rename it. Press Enter to save a name or Escape to cancel. Clear the name to restore the default. These choices follow the live session when moved and reset on restart.
- Open **…** for **Mark as Seen**, workspace moves, interrupt and close. The menu shows actions available for that session.
- Select a row to open its workspace and tab, restore the panel if collapsed and focus the terminal. Answer the request there. Child task names cannot route input.
- Run **Next Agent Needing Input** to cycle through waiting terminals, starting with the oldest request. The default macOS keymap uses **Control+Command+I**. The prefix keymap uses **Control+B**, then **I**. The command works with the list closed.

Asura uses the same catalog for launching agents and recognizing them when they report a known app ID through [OSC 7501](https://www.superlogical.com/rex/docs/build/program-status). An idle report or an identified child can establish identity. A capability query alone creates no row. Ordinary programs can report the same states without appearing as agents. To follow another CLI, focus its terminal and choose **Include current terminal**. A CLI with no structured status shows **Status unavailable**.

## Launch and manage

Choose **New CLI agent** and select the terminal connection. Asura shows cached results while checking the connection’s PATH in the current workspace. This check looks up executable names without starting the agents. Refresh after installing a CLI. Installed agents appear first. Search by name, executable or alias to find other entries in the catalog.

Select a row to open a new tab, or use its split button to open the agent alongside the current panel. With search empty, keys **1–9** launch the corresponding installed agent. Type a search and press **Enter** to launch the first installed match.

Use the options button on a row to customize it, or choose **Advanced** for another executable. Supply one argument per line and an optional working directory. Launch once or give the profile a name and save it for that connection. The options button also lets you edit or delete a saved profile. Asura stores these fields in its settings database. Keep passwords and tokens out of profiles.

Availability and status reporting are independent. A custom profile can identify an agent when its reported app ID matches the saved executable on that connection. Launching an agent adds its terminal to the list even if it sends no status reports.

The launcher accepts a simple executable name and quotes each argument separately. It rejects shell expressions. It checks availability on the target through the workspace's command executor before creating a terminal. Launch uses the existing terminal startup command path. A failed availability check leaves the current panel untouched.

Move and close use normal workspace and panel commands. Interrupt brings the terminal forward, asks for confirmation and checks the active session and input lease before dispatch. A configured multiplexer session opens for review instead of receiving an interrupt through this action. Asura does not route commands to individual inner panes.

## Let a terminal use Asura

Local agents started from **New CLI agent** can use Asura tools by default. On macOS and Linux, Asura also enables access for a built-in agent started directly in a shell when its live status matches the foreground executable reported by the operating system. A status message alone cannot enable access. For wrappers and other unrecognized programs, choose **Include current terminal** for a trusted terminal, or **Allow Asura Tools** if it already appears in the list.

A key on the row indicates access. Every process that can read this terminal’s environment shares that access. To turn it off for the rest of the terminal session, expand the row, open **…** and clear **Allow Asura Tools**. This also revokes access for its workers and leaves the panels open. Choose the same item and confirm to re-enable access.

Inside the agent, run the following commands. The examples use a POSIX shell. On PowerShell, invoke the executable with `& $env:ASURA_CLI`.

```sh
"$ASURA_CLI" whoami
"$ASURA_CLI" tools list
"$ASURA_CLI" tools describe workspace.inspect
"$ASURA_CLI" tools call workspace.inspect '{}'
"$ASURA_CLI" panels list
```

`whoami` works even when access is disabled. It returns the session, panel, tab and workspace IDs, parent and enabled flag. Commands return JSON and use a nonzero exit code for errors. The desktop supplies the executable path, a local pipe name and a random key for each local terminal. Never log, copy or forward the key. If your CLI filters its child environment, preserve `ASURA_CLI`, `ASURA_PIPE` and `ASURA_SESSION_KEY` only for trusted local processes. Reopen terminals created before this version.

For Codex, use `codex --no-daemon` so shell tools inherit this terminal’s environment instead of a shared server’s. Asura adds this flag to the built-in local Codex launcher. Saved profiles use their own arguments. For older versions without the flag, use a custom profile and verify the ID from `whoami` before using tools.

The tool list follows the workspace’s live panels and can include browser actions, file operations, process inspection, terminal input, layout controls and tool sequences. Check each tool’s input schema before use. The workspace comes from the caller. Passing a `workspace_id` is rejected. Tool calls require the active workspace. Each call uses the configured agent policy and any applicable tab override. With no saved policy, the CLI uses Asura’s initial permissions without saving settings or selecting a model. This fallback applies only to the terminal CLI. Asura uses the same approvals, audit and one-operation-at-a-time rules as [external MCP access](agent-tool-sequences-and-mcp.md). Check the agent panel for pending approvals. If switching between internal and external operators, clear the previous run. Inspect the target before retrying any uncertain action.

## Repeat a local investigation

You can check a set of open panels before and after a change without a model account.
Use an authorized local terminal in the active workspace. Run `"$ASURA_CLI" panels list`
and check the workspace, tab and panel IDs. Choose exact IDs from that list.
For example, set `PAGE`, `DB` and `ENGINE` to three IDs for one deployment.

```sh
set -- "browser:$PAGE" "database:$DB" "docker:$ENGINE"
"$ASURA_CLI" panels check preview "$@"
"$ASURA_CLI" panels check before "$@"
# Review the actual page and logs. Make any needed change separately.
"$ASURA_CLI" panels check after "$@"
```

Preview echoes the requested IDs and planned tools without reading the panels.
Before and after each perform the same observations, with one ordinary policy
decision per tool. Reuse the same argument list and order for both phases.
Each request accepts one to six checks. A refusal, missing target or workspace
change stops the sequence. Previous reads remain in the ordinary audit trail.

| Selector | Facts returned |
| --- | --- |
| `browser:ID` | Page load state. A loaded error page can still say ready. |
| `database:ID` | Whether the database panel reports ready. No SQL runs. |
| `docker:ID` | Number of containers in the observation and whether it was truncated. |
| `git:ID` | Dirty state, conflicts and truncation. |
| `statistics:ID` | Observed processes and their working set in bytes. |
| `panel:ID` | Session health and active work for panels supporting `panel.inspect`. |

The JSON result includes a `markdown` preview of timestamped facts. The
number on each line is its position in the requested list. Titles, target
identifiers, addresses, file contents, page bodies and logs are excluded.
Inspect the preview and keep a local note of the target and any intervention
separately. The command never saves a file or sends the result elsewhere.
A panel can reconnect to another destination between checks. Verify the route
and actual service response before drawing a conclusion about recovery.

## Delegate work between panels

For a local **Codex** or **Claude Code** session started from **CLI Agents**, try “Task Claude to write a story.” Asura registers a terminal-specific MCP server named `asura_terminal` for the new process. It offers `delegate_to_agent`, `wait_for_agent`, `reply_to_parent` and `asura_cli`. Workers launched from these agents get the same tools. A provider may require approval before using a tool.

The server communicates over standard input and output and routes each request through the terminal’s existing command channel. It opens no network port, writes no provider settings and works independently of the optional HTTP MCP server. The usual Asura permissions apply. Turning off **Allow Asura Tools** revokes access even if the provider still displays the tools.

### Set up agents you start by hand

In a new local Asura terminal with shell integration enabled, type `codex` as usual. Zsh, Fish and supported Bash versions automatically start interactive Codex sessions with `--no-daemon` and the current terminal’s `asura_terminal` MCP tools. Each session keeps its own panel identity, including when several tabs run Codex at once. No skill setup or hook approval is required for this connection.

This applies only to the integrated shell. Existing aliases and functions take precedence. Use `command codex` to bypass the integration for one launch. Remote sessions, commands such as `codex exec`, and launches that explicitly configure `mcp_servers.asura_terminal` keep their original arguments. For shells without automatic integration, including the system `/bin/bash` on macOS, use the explicit MCP command below.

### Optional skills and startup hooks

To give agents instructions about using Asura, run these commands once in a local Asura terminal. Setup checks your executable search path and agent configuration directories. The preview lists the exact files it would change. Run setup again after installing another agent.

```sh
"$ASURA_CLI" skill setup --dry-run
"$ASURA_CLI" skill setup
"$ASURA_CLI" skill status
```

Start a new session with your usual command, such as `codex` or `claude`. In Codex, review the new SessionStart command in `/hooks` and approve it if you trust it, then start a new session. Claude Code runs hooks in trusted folders. The hook checks for Asura's terminal environment and prints static instructions for finding the current panel and delegating work. It stores no session identifiers or credentials. These are user-level settings, so the provider may ask you to review the hook even outside Asura. The command stays silent there.

| Agent | Skill directory | Startup hook file |
| --- | --- | --- |
| Codex (`codex`) | `~/.agents/skills/asura` | `~/.codex/hooks.json` |
| Claude Code (`claude`) | `~/.claude/skills/asura` | `~/.claude/settings.json` |
| Antigravity CLI (`agy`) | `~/.agents/skills/asura` | `~/.gemini/config/hooks.json` |
| OpenCode (`opencode`), Pi (`pi`) | `~/.agents/skills/asura` | Skill only |

Setup honors absolute paths in `CODEX_HOME`, `CLAUDE_CONFIG_DIR`, `XDG_CONFIG_HOME` and `PI_CODING_AGENT_DIR`. Repeat `--agent NAME` to select specific providers even if detection misses them. With no detected agents, setup installs only the shared skill. `skill install` still installs just the shared and Claude skills. Commands report JSON. A conflict leaves that file alone, including a customized skill or invalid settings.

Use `skill remove --dry-run` to preview cleanup and `skill remove` to remove Asura's entries. Scoped removal such as `skill remove --agent codex` leaves the shared skill available to other agents.

The skill reads the current guide with `"$ASURA_CLI" skill show`. Ask the agent to run that command if the conversation is already open or your client doesn't automatically load skills. Setup leaves tool permissions unchanged. Check `"$ASURA_CLI" whoami` and the key icon if the agent needs access.

For explicit MCP registration from a POSIX shell, use the following commands.

```sh
codex --no-daemon -c "$ASURA_CODEX_MCP"
claude --mcp-config="$ASURA_CLAUDE_MCP"
```

List participating agents and available profiles. Profiles include the built-in catalog and saved launch settings for the connection. A catalog entry alone does not verify installation.

```sh
"$ASURA_CLI" agents list
"$ASURA_CLI" agent profiles
"$ASURA_CLI" agent run claude --name reviewer --split right \
  --role 'Review only. Do not edit files.' \
  --task 'Check the latest diff. Report findings using "$ASURA_CLI" agent reply.'
"$ASURA_CLI" agent wait reviewer
"$ASURA_CLI" agent read reviewer
```

A launch creates a tab by default. Use `--split right` or `--split down` to share the current tab. With `--background`, Asura requests focus back on the caller and collapses the worker if possible. Check `collapsed` in the receipt. Creating a panel, starting the executable and submitting a task are separate actions. If any step fails, inspect the existing panel before starting another worker. A successful launch only confirms command submission. The CLI may still need sign-in or project trust.

Use the session ID or a unique name to address a participant in this workspace. Workers appear indented under their parent when grouped by workspace. Pinned and filtered rows keep their own grouping.

| Command after `"$ASURA_CLI" agent` | Behavior |
| --- | --- |
| `send reviewer 'Check the failing test'` | Submit a tagged prompt to a live agent reporting idle or done over OSC 7501. Busy agents have up to 30 seconds to become ready. Blocked agents require human attention. |
| `post reviewer 'New results available'` | Queue a message for a cooperating local peer without typing into its terminal. |
| `reply 'No findings'` | Queue a result for the parent, even while it is busy. |
| `inbox` / `history` | Drain unread messages and worker status updates, or inspect the latest 64 incoming events without consuming them. Messages live in memory. |
| `wait reviewer` / `wait --children any` / `wait --children all` | Wait up to 90 seconds for status or reports. A blocked worker returns early. Check the returned state and messages before declaring success. |
| `show reviewer` / `read reviewer` | Focus the worker or request its visible screen. |
| `stop reviewer` | Request closure of a direct worker’s panel. This can terminate its process. |
| `limits 3 1` | Lower the tree’s limits to three workers and one level. Only the root can reduce the defaults of eight workers and three levels. |

Use `tools call connections.list '{}'` to find a connection reference for `agent run PROFILE --connection REF`. Remote workers can receive approved prompts when they report readiness. The local command channel is unavailable inside remote, multiplexed and isolated terminals. An external harness can independently use the optional MCP server.

An observed shell return, session end or move to another workspace revokes access for that participant and its descendants. A new recognized agent started in the same shell can participate again unless you turned access off. Workers and terminals moved between workspaces require explicit re-enabling. Where shell integration is unavailable, revoke access manually before reusing a terminal. Treat terminal output and peer messages as untrusted data. Status reports never grant permission. To inspect the agent instructions, run `"$ASURA_CLI" skill show`.

## How terminal status works

The terminal engine observes the PTY even when no renderer is attached. The [activity tracker](../src/Asura.Terminal/TerminalActivityTracker.cs) selects the strongest current evidence in this order.

1. OSC 7501 records supply application identity, working, blocked, idle, done or error states, optional progress and task paths.
2. Asura's OSC 777 `terminal.interactive-state.v1` supplies interactive state until its expiry.
3. OSC 9;4 supplies progress, pause or error until OSC 7501 takes over. A full terminal reset enables legacy progress again.
4. OSC 133 identifies an executing shell command and its exit status. A prompt redraw alone cannot start work.
5. With no integration, sustained newline-delimited plain output after startup can show a recent-output mark. It fades after 1.5 seconds of silence. It cannot establish success, failure, agent identity or a request for input.

A report replaces the entire record at its ID. Children inherit the nearest live ancestor's app ID. Clearing a path removes its subtree, so clearing `a` preserves `ab`. A root clear removes all records. Silence, the alternate screen and soft resets preserve program state. A new prompt or process exit ends live work and retains explicit results for acknowledgement. Idle by itself does not indicate success.

The engine keeps up to 256 program records per session and evicts the least recently updated first. It coalesces progress changes and provides bounded, revisioned snapshots to authorized session observers. Attaching or recovering after a gap starts from a silent baseline. The UI reads these snapshots without scraping screen text or polling the foreground process.

New hidden program requests, failures and completions can trigger Terminal notifications. A short delay lets an explicit notification from the same terminal take precedence. System alerts are rate-limited per terminal. Muting status alerts leaves explicit terminal notifications and bells under their existing settings. Reports are untrusted. The [validator](../src/Asura.Terminal/TerminalProgramStatusProtocol.cs) bounds and sanitizes fields, and native alerts use localized status labels. Reported text cannot select executable commands, approve actions or grant input.

## Compatibility and testing

The [native overlay](../native/ghostty-vt/patches/README.md) backports OSC 7501 to the pinned libghostty-vt parser. Extension ABI 2 preserves the progress and prompt callbacks and adds the program status callback. The parser replies to queries in stream order through the normal PTY response queue. Programs can also send unsolicited reports. Rebuild with `./scripts/build-libghostty-vt.sh` before testing an existing checkout with older native artifacts.

Reporting depends on the CLI version and the entire terminal path. In direct PTYs on macOS arm64, Codex 0.178.0 (`app=codex`) and Claude Code 2.1.337 (`app=claude-code`, using a local model) both reported idle, working, blocked for permission, working again and done. In each case, approving a one-time file write let the job finish. The completion mark stayed on the background workspace until the terminal received focus.

Some questions can be answered while an agent keeps working. Claude Code reported `blocked` with `kind=question` for a multiple-choice prompt. Codex kept its working status for a queued Plan-mode question, even with the choices open. In that case the ring stays blue and **Next Agent Needing Input** skips the session. Open the terminal to answer the queued question.

In a separate signed-out test, Claude Code 2.1.296 queried capabilities and sent a clear report without an app ID. Default tmux 3.7c and GNU Screen 4.00.03 sessions did not forward the probe and report. Test both directions when using SSH, containers, pods or multiplexers. Asura does not install hooks or change remote configuration.

To exercise the UI, run a build in one workspace and start a reporting agent in another. With the agent hidden, report a working root and a blocked child. Confirm the question mark takes priority. Navigate with **Next Agent Needing Input**, clear the child and verify the running ring returns. Complete the job offscreen and open the result to acknowledge it. The independent build should keep its own indicator throughout.
