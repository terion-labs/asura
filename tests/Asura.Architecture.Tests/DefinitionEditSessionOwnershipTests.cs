using System.Reflection;
using Asura.App;
using Asura.App.ViewModels;

namespace Asura.Architecture.Tests;

public sealed class DefinitionEditSessionOwnershipTests
{
    [Fact]
    public void Main_window_does_not_duplicate_definition_edit_state()
    {
        var fields = typeof(MainWindowViewModel).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.DoesNotContain(fields, field => field.Name == "_editingDefinition");
        Assert.DoesNotContain(fields, field => field.Name == "_editingRevision");
        Assert.DoesNotContain(fields, field => field.Name == "_editorName");
        Assert.DoesNotContain(fields, field => field.Name == "_editorDescription");
    }

    [Fact]
    public void Definition_edit_owner_contains_revision_and_save_policy()
    {
        var fields = typeof(DefinitionEditSessionViewModel).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.Contains(fields, field => field.Name == "_definition");
        Assert.Contains(fields, field => field.Name == "_revision");
        Assert.Contains(fields, field => field.Name == "_name");
        Assert.Contains(fields, field => field.Name == "_description");

        Assert.NotNull(typeof(DefinitionEditSessionViewModel).GetMethod(
            nameof(DefinitionEditSessionViewModel.Begin),
            BindingFlags.Instance | BindingFlags.Public));
        Assert.NotNull(typeof(DefinitionEditSessionViewModel).GetMethod(
            nameof(DefinitionEditSessionViewModel.SaveAsync),
            BindingFlags.Instance | BindingFlags.Public));
    }
}
