import { databases, fileProviders, networkRoutes, platforms, providers } from '~/content/facts'

export interface UseCaseComparison {
  before: string
  after: string
}

export interface UseCaseExample {
  tag: string
  title: string
  scenario: string
  points: string[]
  shot: string
  alt: string
}

export interface UseCase {
  slug: string
  /** Short title for nav dropdown and cards. */
  label: string
  /** Audience/role tag shown on homepage cards. */
  audience: string
  /** Crisp one-liner describing the real-world job. */
  summary: string
  /** Concrete tools highlighted on the card. */
  stack: string
  pageTitle: string
  description: string
  hero: {
    eyebrow: string
    headline: string
    emphasis: string
    lede: string
    shot: string
    alt: string
  }
  comparisons: UseCaseComparison[]
  examples: UseCaseExample[]
  faqs: { q: string; a: string }[]
}

export const useCases: UseCase[] = [
  {
    slug: 'remote-servers',
    label: 'SSH & Remote Servers',
    audience: 'Backend & Systems Engineers',
    summary:
      'Open remote localhost in a browser panel, browse files over SFTP, watch processes, and keep builds running across Wi-Fi drops — with nothing installed on the server.',
    stack: 'Ghostty SSH · Remote Browser · SFTP · Processes · tmux',
    pageTitle: 'Asura for SSH & remote Linux servers',
    description:
      'Manage remote Linux servers from one native desktop window: Ghostty SSH terminals, an SSH-routed browser for remote localhost, SFTP files, live process stats, and automatic tmux/Screen continuity with zero server agents.',
    hero: {
      eyebrow: 'For SSH & remote servers',
      headline: 'One SSH connection.',
      emphasis: 'Every tool on the box.',
      lede: 'Stop splitting server work across an SSH client, manual ssh -L tunnels, an SFTP app, and htop. Point Asura’s terminal, browser, files, database, and process panels at any SSH host — nothing to install on the server.',
      shot: 'workspace-terminals.webp',
      alt: 'Four native Asura terminals in a split grid connected to production-api, staging-web, local-dev, and a Docker container',
    },
    comparisons: [
      {
        before: 'Running ssh -L 3000:localhost:3000 every time you need a remote dev server or internal admin panel.',
        after: 'Select the SSH host in Asura’s Browser panel and open localhost:3000 directly. DNS and traffic resolve on the server.',
      },
      {
        before: 'Losing a 20-minute build or migration log when your laptop sleeps or Wi-Fi drops.',
        after: 'Managed tmux / GNU Screen continuity keeps remote processes alive and reattaches automatically with scrollback intact.',
      },
      {
        before: 'Opening Cyberduck for files, TablePlus for SQL, and separate scripts for CPU and memory.',
        after: 'Flip any panel from Local to your SSH host — files, databases, processes, and stats work over the same SSH connection.',
      },
    ],
    examples: [
      {
        tag: 'Real-world example 01',
        title: 'Inspect a private dev server or admin dashboard on a cloud VM',
        scenario:
          'Your service listens on 127.0.0.1:3000 on an internal server with no public port. Open a Browser panel beside your SSH terminal, switch its host picker to that SSH connection, and load http://localhost:3000 directly.',
        points: [
          'Internal hostnames and private subnet IPs resolve on the remote machine, not your laptop.',
          'Refresh the page while watching the server’s access logs stream right next to it.',
          'Save the split view as a screen so you can reopen both panels in one click next time.',
        ],
        shot: 'workspace-browser-remote.webp',
        alt: 'Embedded Chromium browser panel pointed at production-api over SSH loading localhost:3000',
      },
      {
        tag: 'Real-world example 02',
        title: 'Close your laptop mid-build without killing the remote job',
        scenario:
          'Kick off a long compile, backup, or database migration on a remote box, then switch from office Wi-Fi to tethering or close the lid. Asura wraps remote shells in managed asura-* tmux or GNU Screen sessions already on the server.',
        points: [
          'When you reconnect or reopen Asura, the terminal reattaches to the running session with scrollback preserved.',
          'Zero server-side daemon or agent to install — if neither tmux nor Screen exists, Asura falls back cleanly to plain SSH.',
          'Pull up any saved host, screen, or panel instantly from the command palette or global Quick Terminal.',
        ],
        shot: 'overlay-command-palette.webp',
        alt: 'Asura command palette searching commands, connections, screens, workspaces, and sessions',
      },
      {
        tag: 'Real-world example 03',
        title: 'Check runaway CPU, memory, and remote config files without installing agents',
        scenario:
          'A production VM slows down. Point Processes and Statistics at the SSH host to sort live processes and watch CPU, memory, and network graphs — then open Files over SFTP in the next pane to inspect logs or configs.',
        points: [
          `Files supports ${fileProviders.join(', ')} with built-in previews for text, images, PDFs, hex, and archives.`,
          'Monitoring samples using plain commands over your existing SSH session — no exporter ports to open.',
          'Credentials and SSH passphrases stay in macOS Keychain or Linux Secret Service.',
        ],
        shot: 'workspace-process-monitor.webp',
        alt: 'Live sortable process monitor listing PID, CPU, and memory usage inside Asura',
      },
    ],
    faqs: [
      {
        q: 'Does Asura install anything on my Linux servers?',
        a: 'No. Everything remote uses standard SSH and SFTP. Session continuity uses the tmux or GNU Screen already installed on the host, and monitoring uses standard system commands over SSH.',
      },
      {
        q: 'What does the remote browser need on the SSH server?',
        a: 'Only standard SSH TCP forwarding (AllowTcpForwarding yes). You do not need to open firewall ports or run a reverse proxy on the machine.',
      },
      {
        q: 'Does it work with my existing ~/.ssh/config and ssh-agent?',
        a: 'Yes. You can connect with SSH keys, ssh-agent, or passwords, with host-key verification and credentials stored in your OS Keychain or Secret Service.',
      },
    ],
  },
  {
    slug: 'devops',
    label: 'DevOps & Kubernetes',
    audience: 'SREs & Platform Engineers',
    summary:
      'Keep Kubernetes pods, Helm releases, Docker logs, SQL databases, and private dashboards together in saved layouts — with optional AI help gated by explicit approval.',
    stack: 'Kubernetes · Helm · Docker · PostgreSQL · Redis · AI Approvals',
    pageTitle: 'Asura for DevOps, Docker, and Kubernetes',
    description:
      'A native desktop workspace for SREs and platform engineers: Kubernetes workloads, pod logs, Helm history, Docker containers, databases, Redis, and SSH-routed dashboards in one window.',
    hero: {
      eyebrow: 'For DevOps & SREs',
      headline: 'Clusters, containers, and logs',
      emphasis: 'without window sprawl.',
      lede: 'When an alert fires, you shouldn’t spend five minutes opening Lens, Docker Desktop, a SQL client, Chrome, and four terminal tabs. Keep the cluster, container logs, database, and private health page in one saved screen.',
      shot: 'workspace-kubernetes-logs.webp',
      alt: 'Asura Kubernetes panel showing pods across namespaces alongside streaming container logs with previous-container toggle',
    },
    comparisons: [
      {
        before: 'Jumping between kubectl in one terminal, Lens in another window, Docker Desktop, and a browser for metrics.',
        after: 'Inspect pods, previous container logs, Helm revisions, Docker streams, and internal web UIs side by side.',
      },
      {
        before: 'Rebuilding your port forwards and terminal splits every time you get paged for the same service.',
        after: 'Save a per-service screen layout once and reopen your exact incident workspace in one click.',
      },
      {
        before: 'Worrying that an AI coding assistant will run a destructive kubectl command unasked.',
        after: 'Kubernetes actions start turned Off; in Ask mode, every scale, rollback, or manifest apply shows its exact diff and waits for your click.',
      },
    ],
    examples: [
      {
        tag: 'Real-world example 01',
        title: 'Trace a broken deploy from CrashLoopBackOff logs to Helm revision history',
        scenario:
          'A service starts returning 502s after a rollout. Open your saved production screen: inspect unready pods, read the previous crashed container’s logs, and compare recent Helm releases without leaving the window.',
        points: [
          'Uses your existing kubeconfig contexts with live workload updates across namespaces.',
          'Stream pod logs, launch interactive container exec shells, manage port forwards, and view or apply manifests after review.',
          'Track Helm release history, compare revisions, and handle node maintenance in the same native panel.',
        ],
        shot: 'workspace-kubernetes-helm.webp',
        alt: 'Asura Kubernetes panel displaying Helm releases and revision history beside cluster navigation',
      },
      {
        tag: 'Real-world example 02',
        title: 'Inspect local or remote Docker stacks alongside live container logs',
        scenario:
          'Check a staging stack running on a remote host over SSH or your local Docker daemon. Group containers by Compose project, filter streaming logs, inspect volumes and networks, or drop into a container shell.',
        points: [
          'Works against both your local Docker engine and remote daemons reached over SSH.',
          'Stream and search container logs with context lines while keeping your database or Redis panel open beside it.',
          'Note: on Linux the Docker panel is currently read-only; full container lifecycle controls ship on macOS.',
        ],
        shot: 'workspace-docker-logs.webp',
        alt: 'Asura Docker panel listing Compose stacks and containers beside searchable streaming logs',
      },
      {
        tag: 'Real-world example 03',
        title: 'Let the optional AI agent inspect logs — and pause before changing the cluster',
        scenario:
          'Ask the agent to inspect failing pods or propose a replica change. It reads cluster state and presents a typed approval card showing the exact cluster, namespace, and change before anything executes.',
        points: [
          'Kubernetes and desktop capabilities start Off by default — enable only what you want per workspace.',
          'Approve Once or Deny every mutation; secrets stay in your OS Keychain and redacted from chat.',
          'Prefer Claude Code or Codex? Expose Asura tools over the opt-in localhost MCP server with the exact same approvals.',
        ],
        shot: 'workspace-kubernetes-agent.webp',
        alt: 'Kubernetes pods panel beside Asura AI Agent showing an approval card to scale deployment/api from 2 to 3 replicas',
      },
    ],
    faqs: [
      {
        q: 'Does Asura replace kubectl and Helm or work alongside them?',
        a: 'Both. You get a fast native Kubernetes UI for workloads, logs, exec, port forwards, manifests, and Helm history — plus Ghostty terminals right beside it whenever you want raw kubectl.',
      },
      {
        q: 'Can I monitor remote hosts without Prometheus or Datadog agents?',
        a: 'Yes. Asura’s Processes and Statistics panels sample CPU, memory, and network directly over plain SSH, and Kubernetes also integrates with cluster metrics when present.',
      },
      {
        q: 'Is Docker supported on both macOS and Linux?',
        a: 'Yes, though on the current early Linux alpha the Docker panel is read-only (inspecting containers and streaming logs). Full container actions ship on macOS.',
      },
    ],
  },
  {
    slug: 'client-work',
    label: 'Client Networks & VPNs',
    audience: 'Consultants & Multi-Client Teams',
    summary:
      'Run WireGuard, Tailscale, Cisco AnyConnect, and OpenVPN in separate workspaces at the same time — with isolated cookies, SSH connections, and optional Linux VMs.',
    stack: 'WireGuard · Tailscale · AnyConnect · OpenVPN · Isolated VMs',
    pageTitle: 'Asura for consultants and multiple client VPNs',
    description:
      'Keep multiple client environments open simultaneously on one laptop: per-workspace userspace VPNs with a kill switch, separate encrypted browser cookies, and optional persistent Linux VMs.',
    hero: {
      eyebrow: 'For consultants & agencies',
      headline: 'Two client VPNs. One laptop.',
      emphasis: 'Zero cross-contamination.',
      lede: 'Stop disconnecting from Client A’s VPN just to check a ticket for Client B — or watching your corporate VPN break personal calls and browsers. Give each client its own workspace, userspace tunnel, and browser profile.',
      shot: 'settings-networking.webp',
      alt: 'Asura Networking settings listing WireGuard, Tailscale, Cisco AnyConnect, OpenVPN, and SOCKS5 proxy routes with a kill switch',
    },
    comparisons: [
      {
        before: 'Toggling system-wide VPN clients all day because two clients both use private subnets or admin.internal.',
        after: 'Run WireGuard in Workspace A and Cisco AnyConnect or Tailscale in Workspace B simultaneously — your host network stays untouched.',
      },
      {
        before: 'Signing out of AWS, Grafana, or admin dashboards every time you switch browser profiles between clients.',
        after: 'Each workspace has its own encrypted Chromium profile and cookies, so every client dashboard stays signed in separately.',
      },
      {
        before: 'Installing one client’s SDKs, CLI tools, and certificates onto your host OS alongside everyone else’s.',
        after: `On ${platforms.isolation}, flip one switch to isolate a client workspace inside its own persistent Linux VM with only the folders you mount.`,
      },
    ],
    examples: [
      {
        tag: 'Real-world example 01',
        title: 'Keep two client networks open side by side without hijacking your laptop',
        scenario:
          'Client A requires WireGuard; Client B uses Cisco AnyConnect; your own lab sits on a Tailscale exit node. Add all three routes once in Asura Networking and bind each workspace to its own tunnel.',
        points: [
          `Built-in userspace engines for ${networkRoutes.join(', ')} — no kernel extension or system VPN profile required.`,
          'Swap or pause a workspace’s route from the title bar without affecting other workspaces or other apps on your machine.',
          'Built-in kill switch stops routed workspace traffic if a tunnel drops instead of leaking onto your direct connection.',
        ],
        shot: 'workspace-browser-remote.webp',
        alt: 'Embedded Chromium browser routed through an SSH tunnel loading a private internal application',
      },
      {
        tag: 'Real-world example 02',
        title: 'Isolate a sensitive client project inside its own persistent Linux VM',
        scenario:
          'A client repo requires specific Linux toolchains or strict host separation. Turn on Isolate workspace in Workspace Settings to run that workspace’s terminals, browser traffic, files, and database sessions inside a dedicated Linux VM.',
        points: [
          `Persistent by design on ${platforms.isolation}: closing the workspace stops the VM, not its disk, so installed packages stay put.`,
          'Mount only the host folders you choose — read-only or read-write — or mount nothing at all.',
          'Pair VM isolation with a workspace VPN and every process inside the VM can only exit through that tunnel.',
        ],
        shot: 'settings-workspace-editor-isolated.webp',
        alt: 'Workspace editor with Isolate workspace enabled, ubuntu:24.04 image, and read-only/read-write shared folder mounts',
      },
      {
        tag: 'Real-world example 03',
        title: 'Switch between client contexts in one click with color-coded workspaces',
        scenario:
          'Give each client a distinct workspace icon, color, browser session, and saved screens. Jump from a morning standup for Client A straight into a production review for Client B with zero mental overhead.',
        points: [
          'Connections, routes, browser cookies, and saved layouts stay neatly organized per workspace.',
          'Secrets and VPN credentials stay in macOS Keychain or Linux Secret Service, with optional startup PIN encryption.',
          'The AI agent is strictly scoped to the panels inside the workspace it lives in.',
        ],
        shot: 'settings-workspaces.webp',
        alt: 'Workspaces and Screens settings showing named workspaces with Isolated and Custom network badges alongside saved screens',
      },
    ],
    faqs: [
      {
        q: 'Does a workspace VPN change my laptop’s system routing table?',
        a: 'No. Asura runs each tunnel in userspace inside the app. Your regular browser, Slack, video calls, and other workspaces keep using their own routes.',
      },
      {
        q: 'What happens if a client VPN drops unexpectedly?',
        a: 'With the kill switch enabled, routed traffic in that workspace stops rather than silently falling back to your direct connection. Inside an isolated Linux VM, the VM itself has no other route out.',
      },
      {
        q: 'Which platforms support per-workspace VPNs and VM isolation?',
        a: `Per-workspace userspace network routes work on supported macOS and Linux builds. Persistent Linux VM isolation currently requires ${platforms.isolation}; Linux and Windows VM backends are planned.`,
      },
    ],
  },
  {
    slug: 'full-stack',
    label: 'Full-Stack Development',
    audience: 'Product & Full-Stack Developers',
    summary:
      'Combine Ghostty terminals, an embedded browser, 11 SQL databases, Redis, Git diffs, Docker logs, and isolated project VMs in one fast native desktop app.',
    stack: 'Ghostty · Browser · 11 SQL Engines · Redis · Git · Docker',
    pageTitle: 'Asura for full-stack development',
    description:
      'A fast native desktop workspace for full-stack developers: Ghostty terminals, embedded Chromium, PostgreSQL/MySQL/SQLite/ClickHouse, Redis, Git diff & staging, Docker logs, and isolated project environments.',
    hero: {
      eyebrow: 'For full-stack developers',
      headline: 'Shell, browser, database, and Git.',
      emphasis: 'Zero Electron tax.',
      lede: 'Keep your dev server terminal, live app preview, PostgreSQL tables, Redis keys, and Git diff in one crisp native window — and point any of those same panels at staging over SSH when you deploy.',
      shot: 'workspace-terminals.webp',
      alt: 'Asura multi-host terminal grid showing local development, staging, production, and Docker shells side by side',
    },
    comparisons: [
      {
        before: 'Alt-tabbing between a terminal, Chrome, TablePlus, a Redis GUI, Docker Desktop, and a Git client.',
        after: 'Split and save one workspace layout per project with every tool native and wired to the same connections.',
      },
      {
        before: 'Fighting conflicting Node, Python, or Postgres versions across projects on your laptop.',
        after: 'Isolate conflicting projects into persistent Linux VMs (on macOS 26+) so each project keeps its own clean environment.',
      },
      {
        before: 'Paying for separate subscriptions just to browse SQL tables, Redis keys, and SFTP servers.',
        after: '11 SQL database engines, Redis, SFTP/S3/SMB files, Docker, Kubernetes, and Git are all built in and open source.',
      },
    ],
    examples: [
      {
        tag: 'Real-world example 01',
        title: 'Inspect and edit PostgreSQL, MySQL, SQLite, or ClickHouse inline',
        scenario:
          'Testing a checkout flow locally or verifying a migration on staging? Open Database right beside your terminal to filter rows, edit values inline, inspect table structure, and run schema-aware SQL.',
        points: [
          `Built-in support for ${databases.join(', ')}.`,
          'Connect locally or tunnel seamlessly through any saved SSH connection.',
          'Switch between Data, Structure, and Indexes without leaving the panel.',
        ],
        shot: 'workspace-database.webp',
        alt: 'PostgreSQL table browser with inline row editor and SQL query bar inside Asura',
      },
      {
        tag: 'Real-world example 02',
        title: 'Debug cached sessions and TTLs in Redis alongside API logs',
        scenario:
          'An API keeps returning stale user state. Open Redis next to your Docker or terminal logs to scan keys, inspect hashes and JSON trees, check remaining TTLs, or watch pub/sub channels live.',
        points: [
          'Type-aware views for hashes, lists, sets, sorted sets, streams, JSON trees, and time series.',
          'Inspect and adjust TTLs or edit fields directly; works with Standalone, Sentinel, and Cluster setups.',
          'Keep your database, Redis, and Docker log stream open side by side in a saved debugging screen.',
        ],
        shot: 'workspace-redis.webp',
        alt: 'Asura Redis panel displaying scanned keys, TTLs, hash field values, and inline editor',
      },
      {
        tag: 'Real-world example 03',
        title: 'Review diffs, stage hunks, and manage worktrees in the native Git panel',
        scenario:
          'Before pushing a branch, review unstaged changes, stage exact hunks, inspect commit history, switch branches, or jump across Git worktrees without opening another app.',
        points: [
          'Native diff viewer, hunk staging, branches, stashes, worktrees, rebase, cherry-pick, bisect, blame, and commit signing.',
          'Keep local dev servers running in Ghostty terminals right next to your Git diff and embedded browser.',
          'Note: the Git panel currently ships on macOS, with Linux support planned.',
        ],
        shot: 'workspace-git.webp',
        alt: 'Asura Git panel with branches, worktrees, staged/unstaged file tree, and syntax-highlighted diff viewer',
      },
    ],
    faqs: [
      {
        q: 'Does Asura replace my code editor or IDE?',
        a: 'No — keep using VS Code, Neovim, JetBrains, or whatever editor you love. Asura replaces the surrounding sprawl of terminals, SSH tunnels, database GUIs, Redis tools, Docker/K8s dashboards, and VPN switchers.',
      },
      {
        q: 'Can I open a project folder directly from my shell?',
        a: 'Yes. Install the CLI helper from Settings or the Linux package, then run asura open PATH to open a folder straight into a workspace.',
      },
      {
        q: 'Which database engines are included out of the box?',
        a: `${databases.join(', ')}, plus a dedicated Redis key and pub/sub browser.`,
      },
    ],
  },
  {
    slug: 'ai-agent',
    label: 'Safe AI Operations',
    audience: 'Teams Using AI on Real Systems',
    summary:
      'Run an in-process AI agent inside your terminals, SSH-routed browsers, databases, and clusters — with Ask-mode approvals, instant keyboard takeover, and Keychain secret protection.',
    stack: 'BYO Models · Ollama · Ask-Mode Approvals · Instant Override · MCP',
    pageTitle: 'Asura for safe AI-assisted server and dev workflows',
    description:
      'An optional, in-process AI agent that operates inside real SSH terminals, private browsers, databases, and Kubernetes clusters — with explicit approval prompts, instant keyboard takeover, OS Keychain secrets, and localhost MCP.',
    hero: {
      eyebrow: 'For safe AI workflows',
      headline: 'An AI agent that uses your tools.',
      emphasis: 'Under your control.',
      lede: 'Most AI assistants are trapped in a code editor or fire off shell commands blindly. Asura’s in-process agent works inside the exact SSH terminals, private browsers, databases, and clusters you already opened — pausing for approval before changing state.',
      shot: 'workspace-kubernetes-agent.webp',
      alt: 'Asura Kubernetes panel next to the AI Agent proposing a deployment scale from 2 to 3 replicas with Deny and Approve Once buttons',
    },
    comparisons: [
      {
        before: 'Copying and pasting terminal output, SQL errors, and screenshots into a separate AI chat window.',
        after: 'The agent sees the active workspace’s terminals, SSH-routed browser pages, databases, and clusters directly — no server agent required.',
      },
      {
        before: 'Letting an autonomous CLI agent run unreviewed shell commands or accidentally leak environment secrets.',
        after: 'Mutating actions wait for your click in Ask mode, Keychain credentials stay opaque to the model, and typing takes back the terminal instantly.',
      },
      {
        before: 'Paying for another locked-in AI subscription or routing sensitive logs through a third-party cloud proxy.',
        after: 'Bring your own API key, run 100% locally with Ollama, or connect Claude Code / Codex through the opt-in localhost MCP server.',
      },
    ],
    examples: [
      {
        tag: 'Real-world example 01',
        title: 'Approve every mutation with the exact target and preview diff in view',
        scenario:
          'Ask the agent to investigate a failing rollout or scale a deployment. In Ask mode, it gathers read-only evidence first, then stops on a typed approval card showing the exact cluster, resource, and change before running anything.',
        points: [
          'Four capability levels per workspace: Off, Ask (default for changes), Auto (routine/read-only), and time-bounded Full access.',
          'Kubernetes and desktop app automation start Off by default until you explicitly enable them.',
          'Raw secrets pasted into chat stay redacted by default before messages leave your computer.',
        ],
        shot: 'workspace-kubernetes-logs.webp',
        alt: 'Asura Kubernetes panel inspecting pods and streaming container logs before proposing a cluster change',
      },
      {
        tag: 'Real-world example 02',
        title: 'Drive interactive TUIs and remote SSH browsers — and take over with one keypress',
        scenario:
          'The agent types real keystrokes into your terminal (handling vim, CLI wizards, and interactive prompts) and navigates SSH-tunneled web apps via semantic accessibility snapshots instead of guessed pixel coordinates.',
        points: [
          'Zero footprint on remote machines: the agent runs locally in-process and talks over your normal SSH session.',
          'Press any key in a terminal the agent is using and its input lease is revoked immediately.',
          'Switch models mid-conversation without losing visible chat history or workspace context.',
        ],
        shot: 'workspace-browser-remote.webp',
        alt: 'Embedded browser routed through production-api SSH tunnel displaying a private localhost web page',
      },
      {
        tag: 'Real-world example 03',
        title: 'Bring your own model — or connect Claude Code and Codex over localhost MCP',
        scenario:
          'Use your existing provider keys, run local open-weight models through Ollama, or turn on Asura’s opt-in localhost MCP server so external coding agents can operate your panels under the exact same workspace approvals.',
        points: [
          `Supported providers: ${providers.join(', ')}.`,
          'Localhost MCP server is off by default; when enabled, external agents inherit Asura’s permissions, approvals, and audit trail.',
          'Turn AI off completely anytime — every panel in Asura is a full-featured native tool on its own.',
        ],
        shot: 'workspace-terminals.webp',
        alt: 'Multi-host terminal grid inside Asura showing SSH, local, and Docker sessions',
      },
    ],
    faqs: [
      {
        q: 'Does Asura send my data to Terion Labs servers?',
        a: 'No. Asura has no hosted AI proxy and no telemetry. Messages and shared context go only from your computer to the model provider you choose — or never leave your machine when using Ollama.',
      },
      {
        q: 'Can the agent read my SSH keys or database passwords?',
        a: 'No. Secrets live in macOS Keychain or Linux Secret Service, and the agent works with opaque session handles. Note that secrets printed directly to terminal stdout can appear in terminal text you share with a model.',
      },
      {
        q: 'How do I stop the agent if it starts doing the wrong thing in a terminal?',
        a: 'Just type in that terminal. The instant you press a key, Asura revokes the agent’s input lease immediately.',
      },
    ],
  },
]

export function findUseCase(slug: string): UseCase | undefined {
  return useCases.find(item => item.slug === slug)
}
