# Stilo.Office.DevOps

Azure DevOps access for the Project module.

* `Core/` and `Api/` are copied from our `Kodinn.AzureDevOps` library (PAT credential, `VssClient`, resource-area discovery, serializer; the
  `WorkItemTracking` and `Work` areas). Namespaces were renamed to `Stilo.Office.DevOps`. The code under `Api/` is generated: change the
  generator in Kodinn, not these files. It derives from Microsoft's MIT-licensed azure-devops-python-api: keep `THIRD-PARTY-NOTICES.md`.
* `Sync/` is ours: the neutral work item model, the three-way comparison between the plan, the remote items and the last sync, and the store.
