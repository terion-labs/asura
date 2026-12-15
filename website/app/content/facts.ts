// Product facts the pages share. Each list mirrors a registry in the app so
// the site cannot drift from what ships; the source is named next to each.

export const siteUrl = 'https://asura.sh'
export const repoUrl = 'https://github.com/terion-labs/asura'
export const releasesUrl = `${repoUrl}/releases/latest`
// README.md, "Linux": the install steps the Linux archives need.
export const linuxInstallUrl = `${repoUrl}#linux`

// .github/workflows/repository-gate.yml: the assets a tagged release
// publishes. Archive names carry no version, so these "latest" links hold.
export type LinuxCpu = 'x64' | 'arm64'
export type BuildId =
  | 'macos-arm64'
  | `linux-${LinuxCpu}-deb`
  | `linux-${LinuxCpu}-rpm`
  | `linux-${LinuxCpu}-appimage`
  | `linux-${LinuxCpu}-tar`
export type BuildOs = 'macOS' | 'Linux'
export type BuildArchKey = 'apple-silicon' | 'x64' | 'arm64'
export type BuildFitsKey = 'macos' | 'debian' | 'fedora' | 'appimage' | 'tar'

export interface Build {
  id: BuildId
  os: BuildOs
  /** The CPU the download is built for, as the button prints it. */
  arch: string
  archKey: BuildArchKey
  file: '.zip' | '.deb' | '.rpm' | '.AppImage' | '.tar.gz'
  /** Which systems the download installs on, as the menu prints it. */
  fits: string
  fitsKey: BuildFitsKey
  url: string
  checksumUrl: string
}

function build(
  id: BuildId,
  os: BuildOs,
  arch: string,
  archKey: BuildArchKey,
  file: Build['file'],
  fits: string,
  fitsKey: BuildFitsKey,
  asset: string,
  publishedUrl?: string,
): Build {
  const url = publishedUrl || `${releasesUrl}/download/${asset}`
  return { id, os, arch, archKey, file, fits, fitsKey, url, checksumUrl: `${url}.sha256` }
}

function linux(cpu: LinuxCpu): Build[] {
  return [
    build(`linux-${cpu}-deb`, 'Linux', cpu, cpu, '.deb', 'Debian, Ubuntu', 'debian', `Asura-linux-${cpu}.deb`),
    build(`linux-${cpu}-rpm`, 'Linux', cpu, cpu, '.rpm', 'Fedora, RHEL', 'fedora', `Asura-linux-${cpu}.rpm`),
    build(
      `linux-${cpu}-appimage`,
      'Linux',
      cpu,
      cpu,
      '.AppImage',
      'Updates in-app',
      'appimage',
      `Asura-${cpu === 'x64' ? 'x86_64' : 'aarch64'}.AppImage`,
      cpu === 'x64' ? import.meta.env.VITE_APPIMAGE_X64_URL : import.meta.env.VITE_APPIMAGE_ARM64_URL,
    ),
    build(`linux-${cpu}-tar`, 'Linux', cpu, cpu, '.tar.gz', 'Any distribution', 'tar', `Asura-linux-${cpu}.tar.gz`),
  ]
}

export const builds: readonly Build[] = [
  build('macos-arm64', 'macOS', 'Apple silicon', 'apple-silicon', '.zip', 'macOS 13 or later', 'macos', 'Asura-macOS-arm64.zip'),
  ...linux('x64'),
  ...linux('arm64'),
]

/** What the page shows before the visitor's platform is known. */
export const defaultBuild = builds[0]!

// src/Asura.Core/AiProviderCatalog.cs. Only runtime-supported providers.
export const baseProviders = [
  'Anthropic',
  'OpenAI',
  'xAI',
  'DeepSeek',
  'Moonshot AI',
  'OpenRouter',
  'GitHub Copilot',
  'Ollama',
] as const

export const providers = [...baseProviders, 'Any OpenAI-compatible endpoint']

// Catalog entries with isRuntimeSupported: false.
export const providersComingSoon = ['Google', 'Amazon Bedrock']

// src/Asura.Databases/BuiltInDatabaseDrivers.cs
export const databases = [
  'PostgreSQL',
  'MySQL',
  'MariaDB',
  'SQLite',
  'SQL Server',
  'ClickHouse',
  'DuckDB',
  'Oracle',
  'Firebird',
  'CockroachDB',
  'Amazon Redshift',
]

// src/Asura.Core/FileProviderKind.cs
export const baseFileProviders = ['SFTP', 'FTP', 'S3', 'WebDAV', 'SMB'] as const
export const fileProviders = ['local disk', ...baseFileProviders]

// src/Asura.Core/NetworkConnectionKind.cs and NetworkProxyProtocol.cs
export const baseNetworkRoutes = [
  'WireGuard',
  'OpenVPN',
  'Cisco AnyConnect',
] as const

export const networkRoutes = [
  ...baseNetworkRoutes,
  'Tailscale exit node',
  'SOCKS5, HTTP, or HTTPS proxy',
]

export const platforms = {
  shipped: 'macOS 13 or later on Apple silicon',
  linux: 'Linux on x64 and arm64, on X11 or through XWayland',
  upcoming: 'A Windows build is on the way',
}
