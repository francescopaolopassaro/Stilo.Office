# Stilo Office

> **Elegance in Writing** — *Where technology meets the art of creation.*

![Stilo Banner](/assets/StiloNero.png)

Stilo Office is a **lightweight, elegant and free** office suite: write, calculate, present, draw diagrams, edit images and read PDFs in a single window, each document in its own tab. It is built with **Avalonia** (.NET 11) and reuses the **Stilo** components (Writer, Calc, Presentations, Pdf, Diagrams), hosted in a WebView as Blazor pages. The **Images** module is a native Avalonia editor (layers, masks, filters, smart objects, printing) powered by the [`Stilo.Office.Images`](https://www.nuget.org/packages/Stilo.Office.Images) NuGet package.

> ⚠️ **Version 0.1.0 beta** — under active development; expect bugs and breaking changes.

## Screenshots

| Home | Writer |
|---|---|
| ![Home](assets/screenshots/home.png) | ![Writer](assets/screenshots/writer.png) |

| Calc | Images |
|---|---|
| ![Calc](assets/screenshots/calc-office.png) | ![Images](assets/screenshots/images.png) |

| Slides | Pdf |
|---|---|
| ![Slides](assets/screenshots/slides-office.jpg) | ![Pdf](assets/screenshots/pdf-office.jpg) |

### Project (the *Complete sample* project that ships with the module)

| Gantt with critical path | Board (Kanban) |
|---|---|
| ![Gantt](assets/screenshots/project-gantt.png) | ![Board](assets/screenshots/project-board.png) |

| Team | Planning and calendars |
|---|---|
| ![Team](assets/screenshots/project-team.png) | ![Planning](assets/screenshots/project-planning.png) |

| Costs and FinOps | Network diagram |
|---|---|
| ![Costs](assets/screenshots/project-costs.png) | ![Network](assets/screenshots/project-network.png) |

| Documentation (ADR, specifications, runbooks) | Dashboard |
|---|---|
| ![Documentation](assets/screenshots/project-docs.png) | ![Dashboard](assets/screenshots/project-dashboard.png) |

## Features

- **Eight modules in one executable**: Writer (documents, Markdown, HTML, DOCX, PDF), Calc (formulas, multiple sheets, XLSX/CSV/TSV), Presentations (PPTX), Pdf (reading and annotations), Diagrams (Visio VSDX/VSD/VDX and Mermaid), Images, Calendar and Project (below).
- **Project module** (native Avalonia, `.sprj` files), a project planner in the spirit of Microsoft Project:
  - *Planning*: task grid, Gantt with critical and near-critical paths, network (PERT) diagram, Kanban board, dependencies (FS/SS/FF/SF with lag), six constraints, task types (fixed units, duration, work), manual scheduling, up to eleven baselines, subprojects, custom fields, filters and saved views.
  - *Calendars*: public holidays for nine countries, regional holidays (patron saints, Länder, communities, cantons, states), US and UK weekend shifts, and a personal calendar per person (country, region, part-time) that also changes how long a task lasts.
  - *Resources*: team census with roles and rates, availability, absences, meetings, offices, levelling that postpones or splits tasks, monthly timesheet.
  - *Money*: project currency, budget, revenue, costs beyond people, FinOps for cloud and AI, earned value (CPI, SPI, EAC…), S-curve and dashboard with automatic warnings.
  - *Documentation*: architecture decision records, specifications with requirements, runbooks, and attachments that open in the right Stilo module.
  - *Exchange*: Microsoft Project XML import and export, Excel export, printable reports, Azure DevOps synchronisation and a selective import (choose projects, teams and work items; read-only on the server).
  - Slow operations show the Stilo throbber over the whole application.
- **Saved connections**: Settings → Connections keeps the connections to external services (Azure DevOps first). The whole list, names and tokens included, is encrypted in one file tied to your Windows account.
- **Several documents at once**: one tab per document, unsaved-changes indicator, recent files.
- **Light theme** with gold accents, designed to feel modern and calm.
- **6 languages** — English, Italiano, Français, Deutsch, Español, Português — applied to both the shell and the components. A first-run wizard lets you choose the language and file associations.
- **File associations** for Windows, Linux and macOS: double-clicking a `.docx`, `.xlsx`, `.pptx`, `.pdf`… opens Stilo Office in the right module.
- **Printing** is handled by the Stilo components.
- **Images module** (native Avalonia): layers and groups, masks, blend modes, Paint-style brushes, shapes, selections, magic eraser and background removal, text, adjustments and filters, smart objects, CMYK proof, direct printing and PDF export.
- **MCP server for AI assistants** (off by default): lets Claude and other MCP clients drive Stilo Office with a token, per-category permissions, allowed folders and a call log. A setup wizard checks the port and firewall before the first start. See [MCP server](#mcp-server).
- **Installers** for Windows, Linux and macOS built with Velopack.

## Requirements

| | |
|---|---|
| SDK | [.NET 11 SDK](https://dotnet.microsoft.com/download) |
| Windows | WebView2 Runtime (already included in Windows 11) |
| Linux | WebKitGTK (system package) |
| macOS | WKWebView (built into the system) |

The Stilo NuGet packages target `net10.0` and are consumed by a `net11.0` project without issues.

## Build and run

```powershell
git clone https://github.com/francescopaolopassaro/Stilo.Office.git
cd Stilo.Office
```

```powershell
dotnet build Stilo.Office.slnx
dotnet run --project Stilo.Office.App

# open one or more files (one tab each)
dotnet run --project Stilo.Office.App -- document.docx sheet.xlsx
```

## MCP server

Enable it in **Settings → MCP** (a wizard checks the port and explains the firewall; nothing is changed automatically). The server listens only on `127.0.0.1` (Streamable HTTP, default port 8765) and requires a Bearer token.

Client configuration (the *Copy client configuration* button produces it with your token):

```json
{
  "mcpServers": {
    "stilo-office": {
      "type": "http",
      "url": "http://127.0.0.1:8765/mcp",
      "headers": { "Authorization": "Bearer <token>" }
    }
  }
}
```

| Category | Default | Examples |
|---|---|---|
| Read | allow | `list_documents`, `image_info`, `image_get` |
| Write | ask | `open_document`, `image_new`, `image_apply`, `image_draw`, `image_save` |
| Delete | ask | `close_document`, `image_delete_layer` |
| System | ask | `activate_document` |

File paths are restricted to the allowed folders (Documents, Pictures, Downloads by default). Every call is logged.

## Installers and releases

`deploy/pack-installers.ps1` builds Velopack packages (Windows Setup.exe, Linux AppImage, macOS .app). GitHub Actions: `ci.yml` builds on every push; pushing a tag `v*` runs `release.yml`, which publishes the installers to a GitHub Release.

## Project layout

```
Stilo.Office.slnx
├── Stilo.Office.App/      Avalonia executable (native chrome, Blazor host, file associations)
│   ├── Views/             main window, home, setup wizard, settings
│   ├── Blazor/            WebView host and local HTTP server (127.0.0.1 only)
│   ├── locales/           i18n texts in Pkl (Locale.pkl + one file per language)
│   └── wwwroot/           index.html, CSS, throbber
├── Stilo.Office.Blazor/   Razor class library: module pages and file conversions
├── Stilo.Office.Core/     shared state, native bridges, i18n engine (Loc)
├── Stilo.Office.Project/  project-planning engine (scheduler, costs, calendars, MSPDI), no UI
├── Stilo.Office.DevOps/   Azure DevOps client, sync, import and the encrypted connection store
└── Stilo.Office.Project.Tests/  xUnit tests of the Project and DevOps engines
```

## Internationalization (Pkl)

Texts live in `Stilo.Office.App/locales/*.pkl`. `Locale.pkl` is the schema; each language (`it.pkl`, `en.pkl`, …) amends it with a `strings` mapping (key → text, `{0}` placeholders).

- With the [`pkl`](https://pkl-lang.org) CLI on `PATH` (or in `PKL_EXEC`), the files are evaluated by **PklNet.Core**, with Pkl's type validation.
- Without `pkl`, a built-in reader parses the same format, so end users do not need Pkl installed.
- Set `STILO_I18N_PKL=0` to force the built-in reader.

To add a language: copy `en.pkl` to `<code>.pkl`, translate the values and set `code` and `name`.

## Contributing, security, license

- [CONTRIBUTING.md](CONTRIBUTING.md) — how to contribute
- [SECURITY.md](SECURITY.md) — how to report vulnerabilities
- [CHANGELOG.md](CHANGELOG.md) — release history
- [LICENSE](LICENSE) — **MIT** license

- [Issues](https://github.com/francescopaolopassaro/Stilo.Office/issues) — bug reports and feature requests

The official Stilo website is <https://stilo.digitalsolutions.it>.
