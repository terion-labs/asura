using Asura.Agent.Providers;
using Asura.Agent.Runtime;
using Asura.App;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Application.ApplicationUpdates;
using Asura.Application.Localization;
using Asura.Application.Previews;
using Asura.Browser;
using Asura.ConnectionBackend;
using Asura.Core;
using Asura.Databases;
using Asura.DesktopAutomation;
using Asura.Docker;
using Asura.Files;
using Asura.Git;
using Asura.Infrastructure;
using Asura.Mcp;
using Asura.Monitoring;
using Asura.Previews;
using Asura.Redis;
using Asura.SessionHost;
using Asura.Terminal;
using Asura.Updates;
using Microsoft.Extensions.DependencyInjection;

namespace Asura.Desktop;

public static class DesktopComposition
{
    public static ServiceProvider CreateServiceProvider(DesktopProfileConfiguration? profile = null, bool localVault = false)
    {
        profile ??= DesktopProfileConfiguration.CreateDefault();
        var storage = new SqliteStorageOptions(profile.Data.DatabasePath);
        var services = new ServiceCollection();
        services.AddSingleton(profile);
        services.AddSingleton(profile.Data);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<DesktopUpdateShutdown>();
        services.AddSingleton<IApplicationUpdateService>(provider =>
            InstalledApplicationUpdates.Create(
                provider.GetRequiredService<DesktopUpdateShutdown>().RequestAsync));
        services.AddSingleton(provider => new PeriodicUpdateCheck(
            provider.GetRequiredService<IApplicationUpdateService>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(_ => ThemePreference.DefaultFor(CurrentOperatingSystem()));
        // Settings › Notifications decides which sources reach the system;
        // the choice is kept beside the profile, like the window frames.
        services.AddSingleton<INativeNotificationService>(provider =>
            new PreferenceFilteredNotificationService(
                NativeNotificationServiceSelector.CreateForCurrentPlatform(),
                new FileNotificationPreferencesStore(Path.Combine(
                    provider.GetRequiredService<AsuraDataPaths>().DataDirectory,
                    "notification-preferences.json"))));
        // Language & Region: read at the start of the process from the same
        // file (DesktopLocaleStartup); Settings writes it for the next start.
        services.AddSingleton<ILocalePreferencesStore>(provider =>
            FileLocalePreferencesStore.InDataDirectory(
                provider.GetRequiredService<AsuraDataPaths>().DataDirectory));
        services.AddSingleton(provider => new LocaleSettings(
            provider.GetRequiredService<ILocalePreferencesStore>(),
            ProcessLocale.Current ?? LocaleSettings.ForCurrentProcess().Startup));
        services.AddSingleton<IHostAccessibilityPreferencesSource>(_ =>
            HostAccessibilityPreferencesSourceSelector.CreateForCurrentPlatform());
        if (OperatingSystem.IsLinux())
        {
            services.AddSingleton<IHostSystemPaletteSource>(_ => new LinuxSystemPaletteSource());
        }
        services.AddSingleton<IActiveWindowBoundsSource>(_ =>
            ActiveWindowBoundsSourceSelector.CreateForCurrentPlatform());
        // A dedicated, un-audited vault for application-security material,
        // deliberately: the audit sink writes into the very database these
        // keys unlock, so auditing the key fetch would need the key it is
        // fetching. Nothing of the user's credentials goes through it.
        if (localVault)
        {
            services.AddSingleton<LocalVaultKey>();
        }
        services.AddSingleton(provider => new ApplicationSecurityVault(
            localVault ? new PassphraseSecretVault(
                Path.Combine(profile.Data.DataDirectory, LocalVaultKey.DirectoryName, "security"),
                provider.GetRequiredService<LocalVaultKey>()) : PlatformSecretVaultFactory.Create(new SecretVaultFactoryOptions
                {
                    DataDirectory = profile.Data.DataDirectory,
                    ServiceName = profile.SecretServiceName,
                }).Vault));
        services.AddSingleton(provider => new ApplicationEncryptionRuntime(
            provider.GetRequiredService<ApplicationSecurityVault>().Vault,
            storage.DatabasePath,
            // Resolved at re-key time, not construction time: the runtime is
            // built before the database so the very first open has its key
            // in hand.
            () => provider.GetRequiredService<AsuraDatabase>()));
        if (OperatingSystem.IsMacOS())
        {
            services.AddSingleton<IBiometricAuthenticator, MacOsBiometricAuthenticator>();
        }
        services.AddSingleton<IStartupProtection>(provider => new StartupProtectionRuntime(
            provider.GetRequiredService<ApplicationSecurityVault>().Vault,
            profile.Data.DataDirectory,
            timeProvider: null,
            provider.GetRequiredService<ApplicationEncryptionRuntime>()));
        services.AddSingleton<IApplicationEncryption>(provider =>
            provider.GetRequiredService<ApplicationEncryptionRuntime>());
        services.AddSingleton(provider =>
        {
            // Resolved once here rather than inside the provider delegate:
            // that delegate also runs while the container is tearing down,
            // when nothing may be resolved any more.
            var encryption = provider.GetRequiredService<ApplicationEncryptionRuntime>();
            return storage with
            {
                PasswordProvider = () => localVault && encryption.AwaitingUnlock
                    ? throw new InvalidOperationException("Unlock the local vault before opening the database.")
                    : encryption.ConfigDatabasePassword,
            };
        });
        services.AddSingleton(profile.Artifacts);
        services.AddSingleton(profile.Browser);
        services.AddSingleton<AsuraDatabase>();
        services.AddSingleton<IAuditStore, SqliteAuditStore>();
        services.AddSingleton<IAgentRunAuditReader, SqliteAgentRunAuditReader>();
        services.AddSingleton<AgentAuditRecovery>();
        services.AddSingleton(BuiltInAgentTools.Catalog);
        services.AddSingleton<AgentCapabilityBroker>();
        services.AddSingleton<IAgentCapabilityBroker>(provider =>
            provider.GetRequiredService<AgentCapabilityBroker>());
        services.AddSingleton<IAgentAuthorizationConsumer>(provider =>
            provider.GetRequiredService<AgentCapabilityBroker>());
        services.AddSingleton<IAgentMcpRunAuthorityVerifier>(provider =>
            provider.GetRequiredService<AgentCapabilityBroker>());
        services.AddSingleton<AgentTerminalActionComposer>();
        services.AddSingleton<AgentBrowserActionComposer>();
        services.AddSingleton<AgentFileActionComposer>();
        services.AddSingleton<AgentProcessListActionComposer>();
        services.AddSingleton<AgentStatisticsReadActionComposer>();
        services.AddSingleton<AgentDatabaseReadActionComposer>();
        services.AddSingleton<AgentDockerReadActionComposer>();
        services.AddSingleton<AgentKubernetesReadActionComposer>();
        services.AddSingleton<AgentGitActionComposer>();
        services.AddSingleton<AgentMcpToolCallActionComposer>();
        services.AddSingleton<AgentWebToolActionComposer>();
        services.AddSingleton<AgentDesktopActionComposer>();
        services.AddSingleton<AgentPanelActionComposer>();
        services.AddSingleton<AgentWorkspaceLayoutActionComposer>();
        services.AddSingleton<AgentWorkspaceGraphActionComposer>();
        services.AddSingleton<TerminalStartupCommandDispatcher>();
        services.AddSingleton<ISecretAccessAuditSink, SqliteSecretAccessAuditSink>();
        services.AddSingleton(provider => PlatformSecretVaultFactory.Create(
            new SecretVaultFactoryOptions
            {
                DataDirectory = Path.GetDirectoryName(
                    provider.GetRequiredService<SqliteStorageOptions>().DatabasePath),
                LocalKey = provider.GetService<LocalVaultKey>(),
                AuditSink = provider.GetRequiredService<ISecretAccessAuditSink>(),
                ServiceName = profile.SecretServiceName,
            }));
        services.AddSingleton(provider =>
            provider.GetRequiredService<SecretVaultFactoryResult>().Diagnostic);
        services.AddSingleton<ISecretVault>(provider =>
            provider.GetRequiredService<SecretVaultFactoryResult>().Vault);
        services.AddSingleton<ICredentialFieldReader>(_ => new CredentialFieldReader(profile.Data.DataDirectory));
        services.AddSingleton<IPostgresCredentialTest, PostgresCredentialTest>();
        services.AddSingleton(provider =>
        {
            // A local passphrase vault decrypts records to enumerate metadata. Keep
            // password records out of the searchable registration directory.
            ISecretVault CreateVault(string segment) => PlatformSecretVaultFactory.Create(new SecretVaultFactoryOptions
            {
                DataDirectory = Path.Combine(profile.Data.DataDirectory, "workspace-credentials", segment),
                ServiceName = profile.SecretServiceName + ".workspace-credentials." + segment,
                LocalKey = provider.GetService<LocalVaultKey>(),
                AuditSink = provider.GetRequiredService<ISecretAccessAuditSink>(),
            }).Vault;

            var credentials = new WorkspaceCredentials(CreateVault("entries"),
                provider.GetRequiredService<ICredentialFieldReader>(),
                provider.GetService<IBiometricAuthenticator>(), CreateVault("passwords"),
                definitions: provider.GetRequiredService<IDefinitionCatalog>(),
                postgres: provider.GetRequiredService<IPostgresCredentialTest>());
            var protection = provider.GetRequiredService<IStartupProtection>();
            protection.Changed += (_, _) =>
            {
                if (protection.IsLocked)
                {
                    credentials.Lock();
                }
            };
            return credentials;
        });
        services.AddSingleton(new ConnectionCredentialBrokerOptions
        {
            SelfReentry = SelfReentryLaunch.Detect(),
        });
        services.AddSingleton<IConnectionCredentialBroker, ConnectionCredentialBroker>();
        services.AddSingleton(_ => ConnectionRuntimeOptions.Detect());
        var executableLocator = new BundledConnectionEngineExecutableLocator(
            new PathConnectionExecutableLocator());
        services.AddSingleton<IConnectionExecutableLocator>(executableLocator);
        var hasWorkspaceIsolationProvider = false;
        if (new WorkspaceIsolationPlatformResolver().ResolveCurrent()
            is WorkspaceIsolationPlatformSupport.Available { Adapter: var isolationAdapter })
        {
            services.AddSingleton<IWorkspaceIsolationRuntimeInstaller>(_ =>
                new WorkspaceIsolationRuntimeInstaller(isolationAdapter.Installation));
            if (WorkspaceSdkIsolationProvider.FindBundledRuntime()
                is { } runtimeExecutable)
            {
                services.AddSingleton<IWorkspaceIsolationProvider>(_ =>
                    isolationAdapter.CreateProvider(runtimeExecutable, Path.Combine(profile.Data.DataDirectory, "sdk-workspaces")));
                hasWorkspaceIsolationProvider = true;
            }
        }

        services.AddSingleton<INetworkConnectionProvider>(provider =>
            new ProxyNetworkConnectionProvider(
                provider.GetRequiredService<ISecretVault>(),
                provider.GetService<IWorkspaceIsolationProvider>()));
        services.AddSingleton<INetworkPasswordPrompt, AvaloniaNetworkPasswordPrompt>();
        if (hasWorkspaceIsolationProvider)
        {
            services.AddSingleton<IWorkspaceIsolationEgressGuard,
                WorkspaceIsolationEgressGuard>();
        }

        AddVpnProvider(services, NetworkConnectionKind.WireGuard);
        AddVpnProvider(services, NetworkConnectionKind.OpenVpn);
        AddVpnProvider(services, NetworkConnectionKind.AnyConnect);
        AddVpnProvider(services, NetworkConnectionKind.Tailscale);

        services.AddSingleton<IWorkspacePacketGatewayRuntime>(provider =>
            WorkspacePacketGatewayRuntimeFactory.Create(
                provider.GetServices<INetworkConnectionProvider>(),
                provider.GetRequiredService<IConnectionExecutableLocator>(),
                provider.GetRequiredService<ISecretVault>()));
        services.AddSingleton<IWorkspaceNetworkRuntime>(provider =>
            new WorkspaceNetworkRuntime(
                provider.GetServices<INetworkConnectionProvider>(),
                provider.GetService<IWorkspaceIsolationEgressGuard>(),
                provider.GetRequiredService<INetworkPasswordPrompt>(),
                provider.GetRequiredService<IWorkspacePacketGatewayRuntime>(),
                provider.GetRequiredService<ISecretVault>()));
        services.AddSingleton<WorkspaceNetworkRouteRegistry>();
        services.AddSingleton<IWorkspaceNetworkRouteResolver>(provider =>
            provider.GetRequiredService<WorkspaceNetworkRouteRegistry>());

        services.AddSingleton<IConnectionCommandRunner, ProcessConnectionCommandRunner>();
        services.AddSingleton<IConnectionRuntimeAdapter, LocalConnectionRuntimeAdapter>();
        services.AddSingleton<IConnectionRuntimeAdapter, SshConnectionRuntimeAdapter>();
        services.AddSingleton<IConnectionRuntimeAdapter, DockerConnectionRuntimeAdapter>();
        services.AddSingleton<IConnectionRuntimeAdapter, WslConnectionRuntimeAdapter>();
        services.AddSingleton<IConnectionRuntime, ConnectionRuntime>();
        services.AddSingleton<IConnectionCommandExecutor, ConnectionCommandExecutor>();
        services.AddSingleton(provider => new WorkspaceConnectionBackendFactory(
            () => OperatingSystem.IsMacOSVersionAtLeast(26)
                && System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64
                && WorkspaceSdkIsolationProvider.FindBundledRuntime() is { } executable
                ? WorkspaceSdkIsolationProvider.CreateServiceProvider(executable,
                    Path.Combine(profile.Data.DataDirectory, "connection-services"))
                : new ContainerRelayIsolationProvider(provider.GetRequiredService<IConnectionExecutableLocator>(),
                    async (architecture, token) => (await WorkspaceDatabaseBackend.EnsureDefaultArchiveAsync(architecture, token).ConfigureAwait(false)).Path),
            provider.GetRequiredService<IWorkspacePacketGatewayRuntime>(),
            provider.GetRequiredService<ISecretVault>(),
            provider.GetRequiredService<ISshHostKeyTrustStore>(),
            provider.GetRequiredService<Func<DatabaseValueContentStore>>(),
            provider.GetRequiredService<IDatabaseOperationExecutor>(),
            SelfReentryLaunch.Detect()));
        services.AddSingleton<IWorkspaceRuntimeServicesFactory,
            DesktopWorkspaceRuntimeServicesFactory>();
        services.AddSingleton<IDockerEngineClient, DockerEngineClient>();
        services.AddSingleton<IGitCredentialPrompt, AvaloniaGitCredentialPrompt>();
        services.AddSingleton<IGitRepositoryClient, GitRepositoryClient>();
        services.AddSingleton<IGitRepositoryMutationCoordinator,
            GitRepositoryMutationCoordinator>();
        services.AddSingleton<SshKnownHostStore>();
        services.AddSingleton<ISshHostKeyTrustStore>(provider =>
            provider.GetRequiredService<SshKnownHostStore>());
        services.AddSingleton<IConnectionSecurityRuntime, ConnectionSecurityRuntime>();
        services.AddSingleton<SqliteFilePreviewPreferences>();
        services.AddSingleton<IFilePreviewPreferences>(provider =>
            provider.GetRequiredService<SqliteFilePreviewPreferences>());
        services.AddSingleton<IGitPanelPreferences, SqliteGitPanelPreferences>();
        services.AddSingleton<IBrowserHistory, SqliteBrowserHistory>();
        services.AddSingleton<SqliteBrowserProfilePreferences>();
        services.AddSingleton<IBrowserProfilePreferences>(provider =>
            provider.GetRequiredService<SqliteBrowserProfilePreferences>());
        services.AddSingleton<IBrowserProfileAuthenticationResolver,
            BrowserProfileAuthenticationResolver>();
        services.AddSingleton<DesktopBrowserStartup>();
        services.AddSingleton<IBrowserStartupRecovery>(provider =>
            provider.GetRequiredService<DesktopBrowserStartup>());
        services.AddSingleton<IBrowserProfileDataControl>(provider =>
            provider.GetRequiredService<DesktopBrowserStartup>());
        services.AddSingleton(provider => new PreviewContentCache(
            provider.GetRequiredService<IFilePreviewPreferences>(),
            Path.Combine(
                provider.GetRequiredService<LocalArtifactPaths>().CacheDirectory,
                "previews"),
            provider.GetRequiredService<IApplicationEncryption>()));
        services.AddSingleton<IPreviewCacheControl>(provider =>
            provider.GetRequiredService<PreviewContentCache>());
        services.AddSingleton<IInMemoryDatabaseRegistry, SqliteInMemoryDatabaseRegistry>();
        services.AddSingleton(provider => new CatalogFileProviderRuntime(
            provider.GetRequiredService<IDefinitionCatalog>(),
            provider.GetRequiredService<ISecretVault>(),
            provider.GetRequiredService<ISshHostKeyTrustStore>(),
            provider.GetRequiredService<IConnectionSecurityRuntime>(),
            provider.GetRequiredService<IConnectionRuntime>(),
            provider.GetRequiredService<PreviewContentCache>()));
        services.AddSingleton<IFilePanelClient>(provider =>
            provider.GetRequiredService<CatalogFileProviderRuntime>());
        services.AddSingleton<IFileTransferQueueClient>(provider =>
            provider.GetRequiredService<CatalogFileProviderRuntime>());
        services.AddSingleton<FilePanelSessionFactory>();
        services.AddSingleton<WorkspaceFilePanelSessionFactory>();
        services.AddSingleton<IFilePanelSessionFactory>(provider =>
            provider.GetRequiredService<WorkspaceFilePanelSessionFactory>());
        services.AddSingleton<BrowserPanelSessionFactory>();
        services.AddSingleton<IBrowserPanelSessionFactory>(provider =>
            provider.GetRequiredService<BrowserPanelSessionFactory>());
        services.AddSingleton<IAgentWebToolExecutor>(provider => new AgentWebToolExecutor(
            provider.GetRequiredService<IWorkspaceNetworkRouteResolver>(),
            provider.GetRequiredService<DesktopBrowserStartup>().EnsureRunningAsync));
        // Created by the container so the loaded library, its worker threads and
        // the per-run element references are released with it. Where the
        // library is absent the engine reports Unavailable and the desktop
        // tools are never offered (ADR 0061).
        services.AddSingleton<IAgentDesktopAutomationEngine>(_ =>
            AgentDesktopAutomationEngine.Create(
                Path.Combine(profile.Data.DataDirectory, "agent-desktop")));
        services.AddSingleton<SystemMonitorPanelSessionFactory>();
        services.AddSingleton<WorkspaceSystemMonitorPanelSessionFactory>();
        services.AddSingleton<ISystemMonitorPanelSessionFactory>(provider =>
            provider.GetRequiredService<WorkspaceSystemMonitorPanelSessionFactory>());
        services.AddSingleton<IDatabaseTunnelFactory, SshNetDatabaseTunnelFactory>();
        services.AddSingleton<SshNetBrowserTunnelFactory>();
        services.AddSingleton<IDatabaseDiagramWorkerFactory, DatabaseDiagramWorker>();
        services.AddSingleton<Func<DatabaseValueContentStore>>(provider =>
        {
            var directory = Path.Combine(
                provider.GetRequiredService<LocalArtifactPaths>().CacheDirectory,
                "database-results");
            return () => new DatabaseResultContentStore(directory);
        });
        services.AddSingleton<IDatabaseOperationExecutor, DatabaseOperationWorker>();
        services.AddSingleton<IDatabasePanelClient, DatabasePanelClient>();
        services.AddSingleton<IRedisPanelSessionFactory>(provider =>
            new RedisPanelSessionFactory(
                provider.GetRequiredService<IDatabaseTunnelFactory>()));
        services.AddSingleton<DatabasePanelSessionFactory>();
        services.AddSingleton<WorkspaceDatabasePanelSessionFactory>();
        services.AddSingleton<IDatabasePanelSessionFactory>(provider =>
            provider.GetRequiredService<WorkspaceDatabasePanelSessionFactory>());
        services.AddSingleton<DockerPanelSessionFactory>();
        services.AddSingleton<WorkspaceKubernetesPanelSessionFactory>();
        services.AddSingleton<IKubernetesPanelSessionFactory, HostKubernetesConfigurationReview>();
        services.AddSingleton<KubernetesTerminalSessionFactory>();
        services.AddSingleton<IKubernetesTerminalSessionFactory, DesktopKubernetesTerminalSessionFactory>();
        services.AddSingleton<IKubernetesHostedPanelSessionFactory>(provider =>
            provider.GetRequiredService<WorkspaceKubernetesPanelSessionFactory>());
        services.AddSingleton<WorkspaceDockerPanelSessionFactory>();
        services.AddSingleton<IDockerPanelSessionFactory>(provider =>
            provider.GetRequiredService<WorkspaceDockerPanelSessionFactory>());
        services.AddSingleton<GitPanelSessionFactory>();
        services.AddSingleton<WorkspaceGitPanelSessionFactory>();
        services.AddSingleton<IGitPanelSessionFactory>(provider =>
            provider.GetRequiredService<WorkspaceGitPanelSessionFactory>());
        services.AddSingleton<IDatabaseConnectionCatalog, RedisConnectionCatalog>();
        services.AddSingleton<ISqlLanguageService, CalciteSqlLanguageService>();
        // Keep ImageMagick previews unavailable until native decoding runs in a
        // killable worker. Process-global limits reduce risk, but cancellation
        // cannot interrupt an in-process coder that stops making progress.
        services.AddSingleton<IArchiveTableOfContents, ArchiveTableOfContents>();
        // Keep PDF previews unavailable until PDFium runs in a killable worker.
        // Task cancellation cannot interrupt an in-process native parse or
        // render after it starts; the file panel already treats a missing
        // renderer as an unsupported preview rather than a failure.
        services.AddSingleton<IFileProviderProfileRuntime>(provider =>
            provider.GetRequiredService<CatalogFileProviderRuntime>());
        services.AddSingleton<SystemCodexVersion>();
        services.AddSingleton(provider => new CatalogAiProviderRuntime(
            provider.GetRequiredService<IDefinitionCatalog>(),
            provider.GetRequiredService<ISecretVault>(),
            oauthOptions: provider.GetRequiredService<AiProviderOAuthOptions>(),
            routedHandlerFactory: provider.GetRequiredService<WorkspaceNetworkRouteRegistry>().CreateHttpHandler,
            readCodexVersion: provider.GetRequiredService<SystemCodexVersion>().ReadAsync));
        services.AddSingleton<IAiProviderProfileRuntime>(provider =>
            provider.GetRequiredService<CatalogAiProviderRuntime>());
        services.AddSingleton(_ => new AiProviderOAuthOptions(
            gitHubClientId: Environment.GetEnvironmentVariable(
                "ASURA_GITHUB_OAUTH_CLIENT_ID")));
        services.AddSingleton<AiProviderAuthenticationRuntime>();
        services.AddSingleton<IAiProviderAuthenticationRuntime>(provider =>
            provider.GetRequiredService<AiProviderAuthenticationRuntime>());
        services.AddSingleton<IAgentApprovalPrincipal, DesktopAgentApprovalPrincipal>();
        services.AddSingleton<IAgentProviderResolver, CatalogAgentProviderResolver>();
        services.AddSingleton<Asura.Mcp.Server.WorkspaceMcpServer>();
        services.AddSingleton(provider => new Asura.Mcp.Server.LocalMcpServerControl(
            provider.GetRequiredService<Asura.Mcp.Server.WorkspaceMcpServer>(),
            provider.GetRequiredService<DesktopProfileConfiguration>().Data.DataDirectory));
        services.AddSingleton<ILocalMcpServerControl>(provider =>
            provider.GetRequiredService<Asura.Mcp.Server.LocalMcpServerControl>());
        services.AddSingleton<IAgentSessionCheckpointStore, SqliteAgentSessionCheckpointStore>();
        services.AddSingleton<SqliteAgentAttachmentStore>();
        services.AddSingleton<DesktopAgentAttachmentService>();
        services.AddSingleton<IAgentAttachmentService>(provider => provider.GetRequiredService<DesktopAgentAttachmentService>());
        services.AddSingleton<ICliAgentProfileStore, SqliteCliAgentProfileStore>();
        services.AddSingleton<CliAgentRegistry>();
        services.AddSingleton<ICliAgentChannel, AgentCommandChannel>();
        services.AddSingleton<IAgentModelFavoriteStore, SqliteAgentModelFavoriteStore>();
        services.AddSingleton<IAgentAutoRouteStore, SqliteAgentAutoRouteStore>();
        services.AddSingleton<IAgentPolicyPreferenceStore,
            SqliteAgentPolicyPreferenceStore>();
        services.AddSingleton<IMcpServerDiagnosticStore,
            SqliteMcpServerDiagnosticStore>();
        services.AddSingleton<AgentPolicyCoordinator>();
        services.AddSingleton<AgentMcpSessionHost>();
        services.AddSingleton<IAgentMcpSessionHost>(provider =>
            provider.GetRequiredService<AgentMcpSessionHost>());
        services.AddSingleton<IMcpServerDiagnostics>(provider =>
            provider.GetRequiredService<AgentMcpSessionHost>());
        services.AddSingleton<IMcpCredentialSessionInvalidator>(provider =>
            provider.GetRequiredService<AgentMcpSessionHost>());
        services.AddSingleton<IAgentWorkspaceRuntimeFactory,
            DesktopAgentWorkspaceRuntimeFactory>();
        services.AddSingleton(typeof(IDefinitionRepository<>), typeof(SqliteDefinitionRepository<>));
        services.AddSingleton<ILayoutGraphStore, SqliteLayoutGraphStore>();
        services.AddSingleton<IDefinitionCatalog, DefinitionCatalog>();
        services.AddSingleton<IDefinitionBundleStore, SqliteDefinitionBundleStore>();
        services.AddSingleton<IApplicationRunStore, SqliteApplicationRunStore>();
        services.AddSingleton<SqliteRuntimeRecoveryStore>();
        services.AddSingleton<IRuntimeRecoveryStore>(provider =>
            provider.GetRequiredService<SqliteRuntimeRecoveryStore>());
        services.AddSingleton<IRuntimeRecoveryDataControl>(provider =>
            provider.GetRequiredService<SqliteRuntimeRecoveryStore>());
        services.AddSingleton<ILocalArtifactControl, FileSystemLocalArtifactControl>();
        services.AddSingleton<IOnboardingProgressStore, SqliteOnboardingProgressStore>();
        services.AddSingleton<ISessionRestorePreferenceStore,
            SqliteSessionRestorePreferenceStore>();
        services.AddSingleton<SqliteTerminalMultiplexerStore>();
        services.AddSingleton<ITerminalMultiplexingPreferenceStore>(provider =>
            provider.GetRequiredService<SqliteTerminalMultiplexerStore>());
        services.AddSingleton<ITerminalMultiplexerLeaseStore>(provider =>
            provider.GetRequiredService<SqliteTerminalMultiplexerStore>());
        services.AddSingleton<TerminalMultiplexerCoordinator>();
        services.AddSingleton<SqliteRecentSessionStore>();
        services.AddSingleton<IRecentSessionStore>(provider =>
            provider.GetRequiredService<SqliteRecentSessionStore>());
        services.AddSingleton<IRecentSessionRetentionStore>(provider =>
            provider.GetRequiredService<SqliteRecentSessionStore>());
        services.AddSingleton<IRecentSessionHistoryExporter,
            DeterministicRecentSessionHistoryExporter>();
        services.AddSingleton<IDiagnosticsBundleExporter, DeterministicDiagnosticsBundleExporter>();
        services.AddSingleton<IDiagnosticsBundleRequestSource, SafeDiagnosticsBundleRequestSource>();
        services.AddSingleton<IDiagnosticsArtifactPresenter, DesktopDiagnosticsArtifactPresenter>();
        services.AddSingleton<RecentSessionHistory>();
        services.AddSingleton<RuntimeRecoveryWriter>();
        services.AddSingleton<DesktopRunFinalizer>();
        services.AddSingleton<SessionRestoreCoordinator>();
        services.AddSingleton<ApplicationStartupState>();
        services.AddSingleton<ITerminalSessionFactory>(_ =>
            TerminalSessionFactorySelector.CreateForCurrentPlatform());
        services.AddSingleton<ISessionLifecyclePolicy, DesktopLifecyclePolicy>();
        services.AddSingleton<InMemorySessionHostClient>();
        services.AddSingleton<ISessionHostClient>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentTerminalSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentBrowserSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentFileSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentProcessSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentStatisticsSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentDatabaseSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentDockerSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentKubernetesSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentGitSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentPanelSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentWorkspaceGraphSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentWorkspaceLayoutSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentWebToolSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IAgentDesktopSessionHost>(provider =>
            provider.GetRequiredService<InMemorySessionHostClient>());
        services.AddSingleton<IGlobalHotkeyService>(_ =>
            GlobalHotkeyServiceSelector.CreateForCurrentPlatform());
        services.AddSingleton<IScreenColorSampler>(_ =>
            ScreenColorSamplerSelector.Create());
        services.AddSingleton(provider => new OnboardingViewModel(
            provider.GetRequiredService<IOnboardingProgressStore>(),
            provider.GetRequiredService<IDefinitionCatalog>(),
            provider.GetRequiredService<IConnectionRuntime>(),
            provider.GetRequiredService<ISecretVault>().Availability));
        services.AddSingleton<RecoveryDataControlViewModel>();
        services.AddSingleton<LocalArtifactControlViewModel>();
        services.AddSingleton<IProductComponentCatalog, DesktopProductComponentCatalog>();
        services.AddSingleton<IBrowserRendererViewFactory, DesktopBrowserRendererViewFactory>();
        services.AddSingleton<AppearancePreviewCoordinator>();
        services.AddSingleton<WorkspaceDefinitionOccupancy>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindowViewModelFactory>(provider =>
            () => ActivatorUtilities.CreateInstance<MainWindowViewModel>(
                provider,
                MainWindowRole.Additional));
        services.AddSingleton<Asura.App.QuickTerminalController>();
        // Window frames per recovery slot, beside the profile rather than in
        // it: the first window is placed before a startup PIN opens the
        // database. Each window's workspace snapshot is keyed by the same slot.
        services.AddSingleton<Asura.App.IWindowPlacementStore>(provider =>
            new FileWindowPlacementStore(Path.Combine(
                provider.GetRequiredService<AsuraDataPaths>().DataDirectory,
                "window-placement.json")));
        // The one Settings window's page and frame, kept the same way.
        services.AddSingleton<Asura.App.ISettingsWindowStateStore>(provider =>
            new FileSettingsWindowStateStore(Path.Combine(
                provider.GetRequiredService<AsuraDataPaths>().DataDirectory,
                "settings-window.json")));
        services.AddSingleton<Asura.App.App>();
        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        // The engine hands agent-desktop its state directory through the
        // native environment, which must not change while other threads may
        // read it. Create it now, before the UI and browser runtimes start
        // theirs, rather than whenever SessionHost is first resolved.
        _ = provider.GetRequiredService<IAgentDesktopAutomationEngine>();
        return provider;
    }

    private static void AddVpnProvider(
        IServiceCollection services,
        NetworkConnectionKind kind)
    {
        services.AddSingleton<INetworkConnectionProvider>(provider =>
            new IsolatedVpnConnectionProvider(
                kind,
                provider.GetRequiredService<ISecretVault>(),
                provider.GetService<IWorkspaceIsolationProvider>(),
                provider.GetRequiredService<IConnectionExecutableLocator>(),
                Path.Combine(provider.GetRequiredService<AsuraDataPaths>().DataDirectory, "vpn-state"),
                Asura.App.NetworkAuthenticationBrowser.OpenAsync));
    }

    private static HostOperatingSystem CurrentOperatingSystem() =>
        OperatingSystem.IsMacOS()
            ? HostOperatingSystem.MacOS
            : OperatingSystem.IsWindows()
                ? HostOperatingSystem.Windows
                : HostOperatingSystem.Linux;
}
