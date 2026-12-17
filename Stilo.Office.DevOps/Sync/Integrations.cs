using Stilo.Office.Project;

namespace Stilo.Office.DevOps.Sync;

/// <summary>An external project/work tracker the plan can be synchronised with. Azure DevOps is the first; Jira, Asana, Trello, Monday, ClickUp… plug in here.</summary>
public interface IIntegrationProvider
{
    /// <summary>Stable id stored in the project file.</summary>
    string Id { get; }
    string Name { get; }
    /// <summary>Hint shown in the URL field.</summary>
    string UrlHint { get; }
    IWorkItemStore Connect(DevOpsLink link, string token);
}

public static class Integrations
{
    private static readonly List<IIntegrationProvider> All = [new AzureDevOpsProvider()];

    public static IReadOnlyList<IIntegrationProvider> Providers => All;
    public static IIntegrationProvider Get(string? id) => All.FirstOrDefault(p => p.Id == id) ?? All[0];
    public static void Register(IIntegrationProvider provider) { if (All.All(p => p.Id != provider.Id)) All.Add(provider); }
}

public sealed class AzureDevOpsProvider : IIntegrationProvider
{
    public string Id => "azuredevops";
    public string Name => "Azure DevOps";
    public string UrlHint => "https://dev.azure.com/organization";
    public IWorkItemStore Connect(DevOpsLink link, string token) => new AzureDevOpsStore(link, token);
}
