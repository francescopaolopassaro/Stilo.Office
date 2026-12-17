namespace Stilo.Office.DevOps.Sync;

/// <summary>The fields that travel between the plan and the work tracker.</summary>
public enum SyncField { Title, Status, Estimate, Assignee, Start, Finish }

/// <summary>A work item as the plan sees it, whatever the tracker is.</summary>
public sealed class RemoteItem
{
    public int Id { get; set; }
    public int Rev { get; set; }
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public string State { get; set; } = "";
    /// <summary>proposed, inprogress, resolved, completed or removed (the state category of the tracker).</summary>
    public string Category { get; set; } = "proposed";
    public double? EstimateHours { get; set; }
    public string? AssignedToName { get; set; }
    public string? AssignedToUnique { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? Finish { get; set; }
    public int? ParentId { get; set; }
    public List<int> Predecessors { get; set; } = new();
    public string? IterationPath { get; set; }
    public string? Url { get; set; }
}

public sealed class NewRemoteItem
{
    public string Type { get; set; } = "Task";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "proposed";
    public double? EstimateHours { get; set; }
    public string? AssignedToUnique { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? Finish { get; set; }
    public int? ParentId { get; set; }
    public List<int> Predecessors { get; set; } = new();
}

/// <summary>The fields to change on a work item; a null value clears the field.</summary>
public sealed class RemoteChanges
{
    public Dictionary<SyncField, object?> Values { get; } = new();
    public bool IsEmpty => Values.Count == 0;
}

/// <summary>What a work tracker must offer to be synchronised. Azure DevOps is implemented; Jira, Trello and the others would implement this too.</summary>
public interface IWorkItemStore
{
    Task<IReadOnlyList<RemoteItem>> LoadAsync(CancellationToken ct = default);
    Task<RemoteItem> CreateAsync(NewRemoteItem item, CancellationToken ct = default);
    Task<RemoteItem> UpdateAsync(RemoteItem current, RemoteChanges changes, CancellationToken ct = default);
}
