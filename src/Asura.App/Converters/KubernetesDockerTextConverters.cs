using System.Globalization;
using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>
/// Converters that put a bound value into a Kubernetes panel message, in place of
/// a <c>StringFormat</c> with English words.
/// </summary>
public static class KubernetesTextConverters
{
    /// <summary>"Restarts: 3" for a container's restart count, already a string.</summary>
    public static IValueConverter ContainerRestarts { get; } =
        new FuncValueConverter<string?, string>(value => KubernetesText.ContainerRestarts(value ?? string.Empty));

    /// <summary>"Show namespace default".</summary>
    public static IValueConverter ShowNamespace { get; } =
        new FuncValueConverter<string?, string>(value => KubernetesText.ShowNamespaceTooltip(value ?? string.Empty));

    /// <summary>"Show ReplicaSet/web-7d9f".</summary>
    public static IValueConverter ShowOwner { get; } =
        new FuncValueConverter<string?, string>(value => KubernetesText.ShowOwnerTooltip(value ?? string.Empty));

    /// <summary>"Show node worker-1".</summary>
    public static IValueConverter ShowNode { get; } =
        new FuncValueConverter<string?, string>(value => KubernetesText.ShowNodeTooltip(value ?? string.Empty));

    /// <summary>"Revision 12", the number written without grouping.</summary>
    public static IValueConverter HelmRevision { get; } =
        new FuncValueConverter<int, string>(value => KubernetesText.HelmRevisionNumber(value.ToString(CultureInfo.InvariantCulture)));
}

/// <summary>
/// Converters that put a bound value into a Docker panel message, in place of
/// a <c>StringFormat</c> with English words.
/// </summary>
public static class DockerTextConverters
{
    /// <summary>"Connection · Production".</summary>
    public static IValueConverter Connection { get; } = Text(DockerText.ConnectionLabel);

    /// <summary>"Docker 27.1.1".</summary>
    public static IValueConverter EngineVersion { get; } = Text(DockerText.EngineVersionLabel);

    /// <summary>"Containers, 12".</summary>
    public static IValueConverter ContainersNavName { get; } = Count(DockerText.ContainersNavName);

    /// <summary>"Images, 12".</summary>
    public static IValueConverter ImagesNavName { get; } = Count(DockerText.ImagesNavName);

    /// <summary>"Volumes, 12".</summary>
    public static IValueConverter VolumesNavName { get; } = Count(DockerText.VolumesNavName);

    /// <summary>"Networks, 12".</summary>
    public static IValueConverter NetworksNavName { get; } = Count(DockerText.NetworksNavName);

    /// <summary>"3 running".</summary>
    public static IValueConverter RunningContainers { get; } = Count(DockerText.RunningContainerCount);

    /// <summary>"Start every container in web".</summary>
    public static IValueConverter StartStackTooltip { get; } = Text(DockerText.StartStackTooltip);

    /// <summary>"Start web".</summary>
    public static IValueConverter StartStackName { get; } = Text(DockerText.StartStackName);

    /// <summary>"Stop every container in web".</summary>
    public static IValueConverter StopStackTooltip { get; } = Text(DockerText.StopStackTooltip);

    /// <summary>"Stop web".</summary>
    public static IValueConverter StopStackName { get; } = Text(DockerText.StopStackName);

    /// <summary>"Restart the running containers in web".</summary>
    public static IValueConverter RestartStackTooltip { get; } = Text(DockerText.RestartStackTooltip);

    /// <summary>"Restart web".</summary>
    public static IValueConverter RestartStackName { get; } = Text(DockerText.RestartStackName);

    /// <summary>"Pause the running containers in web".</summary>
    public static IValueConverter PauseStackTooltip { get; } = Text(DockerText.PauseStackTooltip);

    /// <summary>"Pause web".</summary>
    public static IValueConverter PauseStackName { get; } = Text(DockerText.PauseStackName);

    /// <summary>"Resume the paused containers in web".</summary>
    public static IValueConverter ResumeStackTooltip { get; } = Text(DockerText.ResumeStackTooltip);

    /// <summary>"Resume web".</summary>
    public static IValueConverter ResumeStackName { get; } = Text(DockerText.ResumeStackName);

    /// <summary>"Docker Containers" for the resource list of a section.</summary>
    public static IValueConverter SectionListName { get; } =
        new FuncValueConverter<DockerPanelSection, string>(section => DockerText.SectionListName(section.ToString()));

    private static FuncValueConverter<string?, string> Text(Func<string, string> format) =>
        new(value => format(value ?? string.Empty));

    private static FuncValueConverter<int, string> Count(Func<long, string> format) =>
        new(value => format(value));
}
