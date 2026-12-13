export interface Workflow {
  slug: string
  title: string
  tools: string
  problem: string
  needs: string
  steps: { action: string; detail: string; shot: string; caption: string }[]
  outcome: string
  tip: string
}

export const workflows: Workflow[] = [
  {
    slug: 'failed-deploy',
    title: 'Find out why a deploy failed',
    tools: 'Kubernetes · Helm · Browser',
    problem: 'Traffic is hitting the gateway, but the API is returning 502s. Before rolling anything back, find out which workload changed and whether its dependency is reachable.',
    needs: 'A kubeconfig with access to the affected namespace, pod logs and Helm history.',
    steps: [
      {
        action: 'Locate the failing pod',
        detail: 'Choose the cluster and namespace in Kubernetes. Check readiness and restart counts for the gateway and its upstream API. A running gateway with an unready API points the investigation upstream.',
        shot: 'workspace-kubernetes',
        caption: 'The workload list puts readiness, restarts and resource use together.',
      },
      {
        action: 'Read the previous container’s logs',
        detail: 'A container can die before you attach. Open Logs, select the previous instance and look for the first connection error. In the 502 example, the API is trying port 5433. Check the database service’s actual port before blaming Postgres.',
        shot: 'workspace-kubernetes-logs',
        caption: 'Keep the selected pod in view while you search its logs.',
      },
      {
        action: 'Compare the last two releases',
        detail: 'If Helm manages the workload, open its release history. Check whether the database endpoint changed. Review the intended revision and any migration implications before deciding whether to roll back or correct the configuration.',
        shot: 'workspace-kubernetes-helm',
        caption: 'Helm history keeps the release revisions beside the cluster.',
      },
      {
        action: 'Check the original request',
        detail: 'Once the change is approved and deployed, watch for a ready replacement pod. Open the original page again. A successful request through the gateway tells you more than a green pod alone.',
        shot: 'workspace-browser-remote',
        caption: 'An SSH-routed browser can reach an internal health endpoint.',
      },
    ],
    outcome: 'The original request succeeds and the new pod stays ready.',
    tip: 'The homepage simulation uses a deployment rollback. For Helm-managed services, follow the release process your team uses.',
  },
  {
    slug: 'remote-localhost',
    title: 'Open a server’s localhost',
    tools: 'SSH · Chromium · Processes',
    problem: 'Your dev server prints localhost:3000. You open that address on your laptop and get the wrong app. Asura lets you choose which machine the browser uses.',
    needs: 'An SSH account with TCP forwarding allowed, and a web app listening on the remote host.',
    steps: [
      {
        action: 'Confirm which machine is listening',
        detail: 'Open a terminal on the SSH host. Check the address and port printed by your dev server. A service listening on 127.0.0.1 is visible to that machine even when the port is closed to the public.',
        shot: 'workspace-terminals',
        caption: 'The title and status bar identify the machine behind each shell.',
      },
      {
        action: 'Change the browser’s host',
        detail: 'Add a Browser panel next to the terminal. In its host selector, replace Local with your SSH connection. Enter the address exactly as the server printed it. Asura sends the browser request through SSH.',
        shot: 'workspace-browser-remote',
        caption: 'The host selector reads production-api while the address remains localhost:3000.',
      },
      {
        action: 'Check the process behind the page',
        detail: 'Point Processes at the same host and search for the service. Refresh the page beside its logs, then save the layout so the next test starts with the same tools.',
        shot: 'workspace-process-monitor',
        caption: 'The process list reads the remote machine over SSH.',
      },
    ],
    outcome: 'You can refresh the private page and see the matching request in the remote logs without setting up a local port forward.',
    tip: 'If the page fails to load, check that the web service is running and the SSH server permits forwarding. A successful shell login alone cannot confirm either.',
  },
  {
    slug: 'client-networks',
    title: 'Work across two client VPNs',
    tools: 'WireGuard · Tailscale · Browser profiles',
    problem: 'Two clients both use dashboard.internal. Each expects a different network and a different login. Keep both open while the rest of your laptop uses its usual connection.',
    needs: 'Two authorized network routes and a separate workspace for each client.',
    steps: [
      {
        action: 'Give each client a workspace',
        detail: 'Name the workspaces after the clients and give each a distinct color. Open a browser in each one. Separate browser profiles let you keep the two sign-ins apart.',
        shot: 'settings-workspaces',
        caption: 'Workspace names and colors help distinguish environments at a glance.',
      },
      {
        action: 'Assign each route once',
        detail: 'Add the approved VPN or proxy connections in Networking. Select the client’s route in each workspace. For example, use a WireGuard peer for one client and a Tailscale exit node for the other.',
        shot: 'settings-networking',
        caption: 'Network settings list the available routes and the application default.',
      },
      {
        action: 'Verify where each request lands',
        detail: 'Open the internal address in both browser panels. Confirm the expected tenant or environment before signing in. For stronger separation on Apple silicon with macOS 26, run the workspace inside its own Linux VM and mount only the folders it needs.',
        shot: 'settings-workspace-editor-isolated',
        caption: 'The optional VM has its own filesystem and network namespace.',
      },
    ],
    outcome: 'Both client dashboards stay signed in. Changing one workspace’s route leaves your other applications alone.',
    tip: 'Outside a VM, programs that ignore proxy settings can bypass a workspace route. A kill switch covers the traffic Asura routes.',
  },
  {
    slug: 'stale-data',
    title: 'Trace a stale API response',
    tools: 'PostgreSQL · Redis · Docker',
    problem: 'A customer updated an order, but the API still returns its old status. Check the stored row, the cached copy and the service that served the request before clearing anything.',
    needs: 'Read access to the application database, Redis and the API container logs. Use a test order you can recognize.',
    steps: [
      {
        action: 'Establish the source of truth',
        detail: 'In Database, select the application schema and look up the test order by ID. Note its status and update time. Confirm you are looking at the environment that handled the request.',
        shot: 'workspace-database',
        caption: 'Browse tables and inspect query results in the same database panel.',
      },
      {
        action: 'Compare the cached value',
        detail: 'Find the corresponding key in Redis. Inspect the value and its remaining lifetime. A stale value with a long expiry points to a missed cache update. A missing key suggests a different explanation.',
        shot: 'workspace-redis',
        caption: 'Inspect the Redis key, value type and expiry without modifying the record.',
      },
      {
        action: 'Correlate the request',
        detail: 'Search the API container logs for the request ID or test order. Look for a cache hit, a failed write or a different upstream. Repeat the request after the entry expires and compare the result.',
        shot: 'workspace-docker-logs',
        caption: 'Filter a container’s log stream while the database and Redis stay open.',
      },
    ],
    outcome: 'You have evidence for which layer returned the stale value before changing production data.',
    tip: 'The Linux Docker panel is read-only. Inspecting logs is enough for this investigation.',
  },
]
