using System.Windows.Input;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public sealed class KubernetesNavigationItem : ObservableObject
{
    private bool _isSelected;
    private bool _isVisible = true;
    public KubernetesNavigationItem(string title, KubernetesApiResource resource, Func<KubernetesNavigationItem, Task> select)
    {
        Title = title;
        ApiResource = resource;
        SelectCommand = new AsyncActionCommand(() => select(this), () => true);
    }
    public string Title { get; }
    public KubernetesApiResource ApiResource { get; }
    public ICommand SelectCommand { get; }
    public bool IsSelected { get => _isSelected; internal set => SetProperty(ref _isSelected, value); }
    public bool IsVisible { get => _isVisible; internal set => SetProperty(ref _isVisible, value); }
}

public sealed class KubernetesNavigationGroup(string category, IReadOnlyList<KubernetesNavigationItem> items) : ObservableObject
{
    private bool _isExpanded = category is "Cluster" or "Workloads";
    public string Category { get; } = category;
    public string Title { get; } = KubernetesResourceNames.GroupTitle(category);
    public IReadOnlyList<KubernetesNavigationItem> Items { get; } = items;
    private bool _isFiltering;
    public bool IsExpanded { get => _isExpanded; set { if (SetProperty(ref _isExpanded, value)) { OnPropertyChanged(nameof(IsOpen)); } } }
    // A filter looks inside every family; folding is remembered for when it clears.
    public bool IsOpen => IsExpanded || _isFiltering;
    public bool HasVisibleItems => Items.Any(item => item.IsVisible);

    internal void ApplyFilter(string filter)
    {
        _isFiltering = filter.Length > 0;
        foreach (var item in Items) { item.IsVisible = !_isFiltering || item.Title.Contains(filter, StringComparison.OrdinalIgnoreCase); }
        OnPropertyChanged(nameof(IsOpen));
        OnPropertyChanged(nameof(HasVisibleItems));
    }
}

internal static class KubernetesResourceNames
{
    // A CRD may reuse a built-in plural — Rancher serves its own "nodes" — so a
    // built-in name and family only apply inside the API groups Kubernetes ships.
    private static bool IsBuiltIn(KubernetesApiResource resource) => resource.Group is "" or "apps" or "batch" or "autoscaling"
        or "policy" or "networking.k8s.io" or "discovery.k8s.io" or "storage.k8s.io" or "rbac.authorization.k8s.io" or "events.k8s.io";

    private static string KindTitle(KubernetesApiResource resource) => resource.Kind + (resource.Kind.EndsWith('s') ? "" : "s");

    internal static string Title(KubernetesApiResource resource) => !IsBuiltIn(resource) ? KindTitle(resource) : resource.Resource switch
    {
        "nodes" => KubernetesText.ResourceTypeNodes,
        "namespaces" => KubernetesText.ResourceTypeNamespaces,
        "events" => KubernetesText.ResourceTypeEvents,
        "pods" => KubernetesText.ResourceTypePods,
        "deployments" => KubernetesText.ResourceTypeDeployments,
        "daemonsets" => KubernetesText.ResourceTypeDaemonSets,
        "statefulsets" => KubernetesText.ResourceTypeStatefulSets,
        "replicasets" => KubernetesText.ResourceTypeReplicaSets,
        "replicationcontrollers" => KubernetesText.ResourceTypeReplicationControllers,
        "jobs" => KubernetesText.ResourceTypeJobs,
        "cronjobs" => KubernetesText.ResourceTypeCronJobs,
        "horizontalpodautoscalers" => KubernetesText.ResourceTypeHorizontalPodAutoscalers,
        "configmaps" => KubernetesText.ResourceTypeConfigMaps,
        "secrets" => KubernetesText.ResourceTypeSecrets,
        "resourcequotas" => KubernetesText.ResourceTypeResourceQuotas,
        "limitranges" => KubernetesText.ResourceTypeLimitRanges,
        "poddisruptionbudgets" => KubernetesText.ResourceTypePodDisruptionBudgets,
        "services" => KubernetesText.ResourceTypeServices,
        "endpoints" => KubernetesText.ResourceTypeEndpoints,
        "endpointslices" => KubernetesText.ResourceTypeEndpointSlices,
        "ingresses" => KubernetesText.ResourceTypeIngresses,
        "ingressclasses" => KubernetesText.ResourceTypeIngressClasses,
        "networkpolicies" => KubernetesText.ResourceTypeNetworkPolicies,
        "persistentvolumeclaims" => KubernetesText.ResourceTypePersistentVolumeClaims,
        "persistentvolumes" => KubernetesText.ResourceTypePersistentVolumes,
        "storageclasses" => KubernetesText.ResourceTypeStorageClasses,
        "csidrivers" => KubernetesText.ResourceTypeCSIDrivers,
        "csinodes" => KubernetesText.ResourceTypeCSINodes,
        "volumeattachments" => KubernetesText.ResourceTypeVolumeAttachments,
        "roles" => KubernetesText.ResourceTypeRoles,
        "rolebindings" => KubernetesText.ResourceTypeRoleBindings,
        "clusterroles" => KubernetesText.ResourceTypeClusterRoles,
        "clusterrolebindings" => KubernetesText.ResourceTypeClusterRoleBindings,
        "serviceaccounts" => KubernetesText.ResourceTypeServiceAccounts,
        _ => KindTitle(resource),
    };

    /// <summary>The navigator group's title for a category from <see cref="Category"/>.</summary>
    internal static string GroupTitle(string category) => category switch
    {
        "Cluster" => KubernetesText.GroupCluster,
        "Workloads" => KubernetesText.GroupWorkloads,
        "Config" => KubernetesText.GroupConfig,
        "Network" => KubernetesText.GroupNetwork,
        "Storage" => KubernetesText.GroupStorage,
        "Access Control" => KubernetesText.GroupAccessControl,
        "Custom Resources" => KubernetesText.GroupCustomResources,
        _ => category,
    };

    internal static (string Group, int Order) Category(KubernetesApiResource resource) => !IsBuiltIn(resource) ? ("Custom Resources", 0) : resource.Resource switch
    {
        "nodes" => ("Cluster", 0),
        "namespaces" => ("Cluster", 1),
        "events" => ("Cluster", 2),
        "pods" => ("Workloads", 0),
        "deployments" => ("Workloads", 1),
        "daemonsets" => ("Workloads", 2),
        "statefulsets" => ("Workloads", 3),
        "replicasets" => ("Workloads", 4),
        "replicationcontrollers" => ("Workloads", 5),
        "jobs" => ("Workloads", 6),
        "cronjobs" => ("Workloads", 7),
        "horizontalpodautoscalers" => ("Workloads", 8),
        "configmaps" or "secrets" or "resourcequotas" or "limitranges" or "poddisruptionbudgets" => ("Config", 0),
        "services" or "endpoints" or "endpointslices" or "ingresses" or "ingressclasses" or "networkpolicies" => ("Network", 0),
        "persistentvolumeclaims" or "persistentvolumes" or "storageclasses" or "csidrivers" or "csinodes" or "volumeattachments" => ("Storage", 0),
        "roles" or "rolebindings" or "clusterroles" or "clusterrolebindings" or "serviceaccounts" => ("Access Control", 0),
        _ => ("Custom Resources", 0),
    };
}
