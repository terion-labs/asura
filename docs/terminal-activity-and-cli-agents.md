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
