using System.Reflection;
using Asura.App.ViewModels;

namespace Asura.Architecture.Tests;

public sealed class MainWindowOwnershipTests
{
    [Theory]
    [InlineData(nameof(MainWindowViewModel.AgentWorkspaceScope), typeof(AgentWorkspaceScopeViewModel))]
    [InlineData(nameof(MainWindowViewModel.AiProviderSettings), typeof(AiProviderSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.AppearanceSettings), typeof(AppearanceSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.DatabaseConnectionSettings), typeof(DatabaseConnectionSettingsCoordinator))]
    [InlineData(nameof(MainWindowViewModel.DefaultAgentPolicySettings), typeof(DefaultAgentPolicySettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.DefinitionEdit), typeof(DefinitionEditSessionViewModel))]
    [InlineData(nameof(MainWindowViewModel.DefinitionSettings), typeof(DefinitionSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.FileProviderSettings), typeof(FileProviderSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.FileTransferState), typeof(FileTransferViewModel))]
    [InlineData(nameof(MainWindowViewModel.History), typeof(RecentSessionHistoryViewModel))]
    [InlineData(nameof(MainWindowViewModel.Launcher), typeof(LauncherViewModel))]
    [InlineData(nameof(MainWindowViewModel.McpServerSettings), typeof(McpServerSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.RuntimeGraph), typeof(RuntimeWorkspaceGraphCoordinator))]
    [InlineData(nameof(MainWindowViewModel.RuntimeRecovery), typeof(RuntimeWorkspaceRecoveryCoordinator))]
    [InlineData(nameof(MainWindowViewModel.SavedScreenSettings), typeof(SavedScreenSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.SecretSettings), typeof(SecretSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.TerminalConnectionSettings), typeof(TerminalConnectionSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.TerminalContinuity), typeof(TerminalContinuitySettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.TerminalSettings), typeof(TerminalSettingsViewModel))]
    [InlineData(nameof(MainWindowViewModel.WorkspaceAutoSave), typeof(WorkspaceAutoSaveCoordinator))]
    [InlineData(nameof(MainWindowViewModel.WorkspaceSettings), typeof(WorkspaceSettingsViewModel))]
    public void Main_window_exposes_a_single_read_only_owner(string name, Type ownerType)
    {
        var shell = typeof(MainWindowViewModel);
        var property = shell.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
        Assert.NotNull(property);
        Assert.Equal(ownerType, property.PropertyType);
        Assert.True(property.GetMethod?.IsPublic);
        Assert.Null(property.SetMethod);
        Assert.Single(
            shell.GetFields(BindingFlags.Instance | BindingFlags.NonPublic),
            field => field.FieldType == ownerType);
    }
}
