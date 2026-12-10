# Stilo Office — Piano di progetto e fasi

> Documento di lavoro per **riprendere il progetto in caso di blocco**.
> Aggiornare lo stato delle fasi (☐ → ☑) e le note man mano che si procede.
> Ultimo aggiornamento: 2026-12-10 (versione 0.1.0 beta — vedi `Kodinn.md`, `CHANGELOG.md`)

---

## 1. Obiettivo

Creare **Stilo Office**: un pacchetto di programmi "in stile office" costruito con
**Avalonia** (**.NET 11**), **stile chiaro**, moderno e accattivante, che gira su
**Windows, Linux e macOS**, riusando le librerie **Stilo** (di nostra proprietà,
licenza MIT) e **associando tutti i tipi di file gestiti dai pacchetti Stilo**.

Le librerie Stilo sono componenti **Razor/Blazor**: in Kodinn girano dentro la
`BlazorWebView` di MAUI. Avalonia non esegue Razor nativamente, quindi l'unico
modo per riusarle è ospitare Blazor dentro un **WebView** nell'app Avalonia.

> **Target: .NET 11** (deciso dall'utente il 2026-12-09). I pacchetti Stilo sono
> `net10.0`, ma un progetto `net11.0` li consuma senza problemi (compatibilità
> all'indietro di .NET). .NET 10 **non** è un vincolo.

---

## 2. Decisioni assunte (confermate dall'utente)

| # | Decisione | Scelta |
|---|-----------|--------|
| D1 | Struttura | **Un'unica app** "Stilo Office" con tutti i moduli (Writer, Calc, Presentazioni, Pdf) — un solo eseguibile, un solo handler per tutte le associazioni file (stile LibreOffice). |
| D2 | Ambito | **Tutti i moduli subito** (Writer + Calc + Presentazioni + Pdf insieme fin dal primo giro). |
| D3 | Tema | **Chiaro**, moderno e accattivante. |
| D4 | Target | **.NET 11**, cross-platform Windows / Linux / macOS. (.NET 10 non è un vincolo.) |

---

## 3. Risultati della ricerca tecnica (Fase 0 — COMPLETATA)

### 3.1 Librerie Stilo (pacchetti NuGet, da `Kodinn.csproj`)

| Pacchetto | Versione | Ruolo |
|-----------|----------|-------|
| Stilo.Editor | 1.4.3 | Writer (porta con sé Stilo.Documents e Stilo.Maestro) |
| Stilo.Documents | 1.3.4 | Word/PDF/HTML/Markdown, QR e codici a barre |
| Stilo.Maestro | 1.1.0 | Correttore ortografico (dizionari `.dix`) |
| Stilo.Calc | 1.2.0 | Foglio di calcolo (componente UI) |
| Stilo.Calc.Engine | 1.2.1 | Motore del foglio di calcolo |
| Stilo.Presentation | 1.2.0 | Presentazioni (componente UI) |
| Stilo.Presentation.Engine | 1.1.1 | Modello delle presentazioni |
| Stilo.Pdf | 1.1.0 | Visualizzatore/editore PDF |
| Stilo.Reports | 1.2.3 | Report |
| Stilo.Theme | 1.2.2 | Tema / ribbon |

Tutti targettano **`net10.0`** → consumabili da un'app `net11.0`.
Sono su nuget.org e **già presenti nella cache locale**
(`%USERPROFILE%\.nuget\packages\stilo.*`).

### 3.2 API di registrazione servizi (da `Kodinn/MauiProgram.cs`, righe 228-240)

```csharp
Stilo.Editor.ServiceRegistration.AddStiloEditor(builder.Services);
Stilo.Maestro.ServiceRegistration.AddStiloMaestro(builder.Services, o => o.DictionaryProvider = async (code, ct) => { ... });
Stilo.Calc.ServiceRegistration.AddStiloCalc(builder.Services);
Stilo.Presentation.Ui.ServiceRegistration.AddStiloPresentation(builder.Services);
Stilo.Pdf.ServiceRegistration.AddStiloPdf(builder.Services);
Stilo.Reports.ServiceRegistration.AddStiloReports(builder.Services);
```

I dizionari Maestro si leggono dal pacchetto: `wwwroot/_content/Stilo.Maestro/dictionaries/{code}.dix`.

### 3.3 Componenti Razor (da `Kodinn/Components/Pages/*.razor`)

- **Writer**: `StiloEditor` (`Stilo.Editor.Components`) — opzioni `EditorOptions`/`RibbonOptions` (`Stilo.Editor.Models`), convertitori `DocxToHtmlConverter`/`PdfToHtmlConverter` (`Stilo.Documents.Converters`).
- **Calc / Presentazioni / Pdf**: `StiloCalc`, `StiloPresentation`, `StiloPdf` — ribbon condiviso `StiloRibbonOptions`/`StiloRibbonItem` (`Stilo.Theme.Ribbon`).
- Namespace aggiuntivi: `Stilo.Calc`, `Stilo.Calc.Components`, `Stilo.Pdf`, `Stilo.Pdf.Components`, `Stilo.Presentation.Ui`, `Stilo.Presentation.Ui.Components`.

### 3.4 Tipi file gestiti da Stilo (da `CoWorkDocumentService` / `CoWorkOfficeService`)

| Modulo | Estensioni |
|--------|-----------|
| **Writer** | `.docx` `.dotx` `.html` `.htm` `.md` `.markdown` `.txt` `.pdf` |
| **Calc** | `.xlsx` `.xlsm` `.xltx` `.csv` `.tsv` |
| **Presentazioni** | `.pptx` `.potx` |
| **Pdf** | `.pdf` |

→ Elenco completo da **associare** (tutti i formati Stilo):
`.docx .dotx .html .htm .md .markdown .txt .pdf .xlsx .xlsm .xltx .csv .tsv .pptx .potx`

### 3.5 Pacchetti per l'hosting Blazor in Avalonia — confronto

| Pacchetto | Verdetto | Motivo |
|-----------|----------|--------|
| **Microsoft.AspNetCore.Components.WebView 11.0.x** | ✅ **Scelto** | Pacchetto **standalone ufficiale Microsoft** (18 mln download), versione **11.0.x = .NET 11**, fornisce `WebViewManager` e tutta l'infrastruttura Blazor-in-WebView (la stessa che usa Photino.Blazor). |
| **Avalonia.Controls.WebView 12.x** | ✅ **Scelto** | WebView ufficiale Avalonia (WebView2 su Windows, WebKitGTK su Linux, WKWebView su macOS). |
| **CheapAvaloniaBlazor 4.0.0** | ⚠️ Alternativa (scartata) | Ora compatibile (`net11.0`, Avalonia 12.1.4), ma **trascina MudBlazor + Photino + Velopack + CheapHelpers**: troppo opinionated per un tema nostro. Utile solo come riferimento/ripiego se l'host proprio blocca. |
| **Baksteen.Avalonia.Blazor 0.6.0** | ❌ Non adatto | Target **`net9.0-windows7.0`** + `...WebView.WindowsForms`: **solo Windows**, niente Linux/macOS. |

**Architettura scelta:** costruire un host **nostro e sottile** =
`Avalonia.Controls.WebView` (controllo WebView nativo) +
`Microsoft.AspNetCore.Components.WebView` 11.0.x (plumbing Blazor: `WebViewManager`) +
una **Razor Class Library** `Stilo.Office.Blazor` con l'UI dei moduli Stilo.

### 3.6 Protocollo di hosting Blazor in WebView (VERIFICATO su pacchetti reali)

Risultati della riflessione su `Microsoft.AspNetCore.Components.WebView 11.0.1`
e `Avalonia.Controls.WebView 12.1.2` + lettura di `blazor.webview.js` e del
sorgente ufficiale di `WebViewManager`:

**API di `WebViewManager` (classe astratta da sottoporre):**
```csharp
public WebViewManager(IServiceProvider provider, Dispatcher dispatcher, Uri appBaseUri,
                      IFileProvider fileProvider, JSComponentConfigurationStore jsComponents,
                      string hostPageRelativePath);
protected abstract void NavigateCore(Uri absoluteUri);        // → webView.Navigate(uri)
protected abstract void SendMessage(string message);           // → lato JS (vedi sotto)
protected void MessageReceived(Uri sourceUri, string message); // ← chiamare quando il JS parla
protected bool TryGetResponseContent(string uri, bool allowFallbackOnHostPage,
    out int statusCode, out string statusMessage, out Stream content, out IDictionary<string,string> headers);
public Task AddRootComponentAsync(Type componentType, string selector, ParameterView parameters);
internal Task AttachToPageAsync(string baseUrl, string startUrl); // invocato dal messaggio IPC "AttachPage"
```
- Nel costruttore viene applicato `StaticWebAssetsLoader`: cerca
  `{NomeEntryAssembly}.staticwebassets.runtime.json` accanto all'eseguibile e,
  se presente, risolve `wwwroot` e `_content/...` dei pacchetti (compresi quelli Stilo).
- `Dispatcher` astratto con 4 metodi `InvokeAsync` + `CheckAccess`. L'unica
  implementazione concreta nel framework (`RendererSynchronizationContextDispatcher`)
  è **internal** → **scrivere una nostra `Dispatcher`** (semplice).
- `JSComponentConfigurationStore` è public con ctor `public()`.
- Esiste `services.AddBlazorWebView()` (extension nel pacchetto).

**Trasporto JS ⇄ .NET (contratto di `blazor.webview.js`):**
- JS → .NET: `window.external.sendMessage("__bwv:" + JSON.stringify([tipo, ...args]))`
  → l'host deve chiamare `MessageReceived(uriDiPagina, messaggio)`.
- .NET → JS: il JS registra il proprio handler con `window.external.receiveMessage(cb)`
  → l'host deve invocare `cb(messaggio)` (via `InvokeScript`, codaordinata).
- **`window.external` NON è definito dal JS**: lo definisce l'host con uno shim.
- Avvio: dopo il caricamento della pagina il JS manda `Ht("AttachPage", baseURI, location.href)`
  → scatena `AttachToPageAsync` e da lì vengono renderizzati i root component.

**Capacità di `Avalonia.Controls.NativeWebView` (12.1.2):**
- JS → .NET: inietta `window.external.invokeCSharpAction(data)` a ogni creazione
  documento (`AddScriptToExecuteOnDocumentCreated` sull'host) → evento pubblico
  `WebMessageReceived` (`e.Body`).
- .NET → JS: **solo** `Task<string> InvokeScript(string)` (nessun `PostWebMessage` pubblico).
- `WebResourceRequested` espone **solo** `Request`, senza API di risposta →
  **non si possono intercettare/rispondere richieste HTTP**.
- `ShowPrintUI()` (dialogo stampa nativo) e `PrintToPdfStreamAsync()` disponibili
  su **Windows e macOS**, **non su Linux** (cfr. matrice supporto docs Avalonia).

**Architettura host derivata (definitiva):**
1. **Server HTTP locale** (`127.0.0.1:porta casuale`) che risponde a ogni
   richiesta con `TryGetResponseContent` del nostro sottoclasse di `WebViewManager`
   (così serviamo `wwwroot`, `_framework/blazor.webview.js` e `_content/Stilo.*/*`
   senza dover intercettare le richieste del WebView).
2. `appBaseUri = http://127.0.0.1:porta/` (verifica origine in `MessageReceived` ok).
3. Shim nello `index.html` dell'host **prima** di `blazor.webview.js`:
   ```html
   <script>
     window.external = window.external || {};
     window.external.sendMessage = m => invokeCSharpAction(m);
     window.external.receiveMessage = cb => { window.__blazorReceive = cb; };
   </script>
   <script src="_framework/blazor.webview.js"></script>
   ```
4. `SendMessage(msg)` → coda di `InvokeScript("window.__blazorReceive(" + JSON + ")")`.
5. `WebMessageReceived` → `MessageReceived(currentPageUri, e.Body)`.
6. Dopo il primo `AttachPage` (o su `NavigationCompleted`) → `AddRootComponentAsync`.

### 3.7 Versioni disponibili

- **.NET SDK installati**: `9.0.321`, `10.0.100-rc.1.25451.107`, **`11.0.101` (GA)**.
  ✅ SDK .NET 11 GA presente → build `net11.0` possibile da subito.
- **Avalonia**: linee stabili **11.3.23** e **12.2.1**; `Avalonia.Controls.WebView` ha **11.3.x** e **12.1.2**.
  → Target di partenza: **Avalonia 12.x** (ultima), da verificare in Fase 0 con `Avalonia.Controls.WebView` 12.1.2.

### 3.8 Architettura della shell (determinata il 2026-12-10)

La chrome è **tutta Avalonia**, la WebView vive solo dentro il contenuto dei moduli:

```
Window (MainWindow.axaml)
├── Barra alta: logo "Stilo.Office" + menu Stilo (Nuovo / Apri / Associazioni / Impostazioni)
├── Tab sessioni (visibile solo se ci sono sessioni)  ← più documenti aperti contemporaneamente
├── Rail moduli: Home / Writer / Calc / Presentazioni / Pdf
└── Contenuto: NativeWebView (Blazor) + HomeView nativa sovrapposta quando non c'è sessione
```

- **`Stilo.Office.Core/OfficeShellState`** (singleton): `Sessions` (`ObservableCollection<OfficeSession>`)
  + `ActiveSession` + evento `Changed`. Sia la chrome Avalonia sia il layout Blazor si
  agganciano a questi eventi → **nessun messaggio IPC per il cambio tab/modulo**.
- **`OfficeSession`**: `Module`, `Path`, `Title`, `IsSelected`, `IsDirty` e `Document`
  (lo stato vivo del modulo: `WriterDoc`, `CalcDoc`, `DeckDoc`, `PdfDoc` in
  `Stilo.Office.Blazor/Documents/`). Cambiare tab = cambiare la `Session` della pagina:
  il componente viene ricreato (`@key=session.Id`) e rilegge il proprio stato.
- **`UiThread.Post`** (Core): marshaller impostato dal `Program` di Avalonia
  (`Dispatcher.UIThread.Post`) — le notifiche partite dal lato Blazor arrivano sul thread UI.
- **`NativeBridge`** (Core): delegate `OpenFile`/`SaveFile` impostate da `MainWindow` →
  il lato Blazor apre/salva con i **dialoghi nativi di Avalonia** (`StorageProvider`).
- **Apertura file**: `MainWindow.OpenPath(path)` → dedup per percorso →
  `FileFormats.ModuleOf(path)` → `NewSession(module, path)`; la pagina carica il contenuto in
  `OnParametersSetAsync` **prima** del primo render (così il `Value` iniziale del componente
  Stilo è già il documento). Argomenti di riga di comando gestiti in `OnOpened`.
- **Conversioni file** (`Stilo.Office.Blazor/Documents/DocumentIO.cs`): porting di
  Kodinn — legge `.docx .dotx .pdf .html .md .txt` → HTML, `.xlsx .csv .tsv` → `CalcEngine`,
  `.pptx .potx` → deck, `.pdf` → byte; salva per estensione (docx/html/md/txt + byte xlsx/pptx/pdf),
  scrittura atomica (`.stilo-tmp` + `File.Move`).

---

## 4. Struttura solution (attuale)

```
Stilo.Office/
├── FASI-PROGETTO.md              ← questo documento
├── Stilo.Office.slnx
├── Stilo.Office.App/             ← eseguibile Avalonia (AssemblyName: StiloOffice)
│   ├── Program.cs                ← DI + marshaller UI thread + argomenti CLI
│   ├── App.axaml / App.axaml.cs
│   ├── Views/                    ← CHROME NATIVA
│   │   ├── MainWindow.axaml(.cs)     barra logo + menu Stilo, rail, tab sessioni, WebView
│   │   ├── HomeView.axaml(.cs)        home (hero + card moduli)
│   │   ├── NewDocumentWindow.axaml(.cs) wizard "Nuovo documento"
│   │   └── SettingsWindow.axaml(.cs)   impostazioni + associazioni file
│   ├── Systems/FileAssociations.cs    registro Windows / .desktop+mimeapps Linux / Info.plist macOS
│   ├── Blazor/                   ← host Blazor (OfficeWebViewManager, BlazorHost, AppServices)
│   └── wwwroot/                  ← index.html, css/app.css
├── Stilo.Office.Blazor/          ← Razor Class Library: pagine moduli + conversioni file
│   ├── Layout/OfficeLayout.razor      render della sessione attiva
│   ├── Pages/(Writer|Calc|Presentations|Pdf).razor   [Parameter] OfficeSession
│   ├── Documents/(DocumentIO|SessionDocs).cs
│   └── Components/OfficeApp.razor
└── Stilo.Office.Core/            ← stato condiviso e ponti (nessuna dipendenza esterna)
│   ├── OfficeShellState.cs       sessioni + active + eventi (UiThread marshaller)
│   ├── FileFormats.cs            estensioni, ModuleOf, etichette
│   ├── NativeBridge.cs           dialoghi apri/salva nativi → lato Blazor
│   └── OfficeRecents.cs          file recenti (JSON per utente, con eventi)
```

---

## 5. Fasi

### ☑ Fase 0 — Verifiche preliminari (COMPLETATA)
- [x] Target fissato a **.NET 11** (SDK 11.0.101 GA installato).
- [x] Scelta versioni: **Avalonia 12.2.1** + **Avalonia.Controls.WebView 12.1.2** + **Microsoft.AspNetCore.Components.WebView 11.0.1**.
- [x] `dotnet restore` riuscito per tutti e 3 i progetti (Stilo net10.0 su net11.0 ok).
- [x] API `WebViewManager`, trasporto JS⇄.NET, `NativeWebView`, Dispatcher: tutto verificato → vedi **§3.6**.

### ☑ Fase 1 — Scaffold della solution (COMPLETATA 2026-12-09)
- [x] `Stilo.Office.slnx` (nuovo formato dell'SDK 11) + 3 progetti su `net11.0`: App (eseguibile
      `StiloOffice`), Blazor RCL, Core.
- [x] Referenze: Avalonia 12.2.1 (+ Desktop/Fluent/Inter), `Avalonia.Controls.WebView` 12.1.2,
      `Microsoft.AspNetCore.Components.WebView` 11.0.1 (+ `GeneratePathProperty`), tutti i pacchetti Stilo.
- [x] `dotnet build` → 0 errori.

### ☑ Fase 2 — Host Blazor in Avalonia (COMPLETATA 2026-12-09)
- [x] `OfficeWebViewManager : WebViewManager` (in `Stilo.Office.App/Blazor/`): `NavigateCore` →
      `NativeWebView.Navigate`; `SendMessage` → coda ordinata di `InvokeScript`
      (`window.__blazorReceive(...)`); `WebMessageReceived` → `MessageReceived` con verifica origine.
- [x] `InlineDispatcher : Dispatcher` (gli eventi arrivano già sul thread UI di Avalonia).
- [x] **Server HTTP locale** con `TcpListener 127.0.0.1:porta` (evita i vincoli admin di
      `HttpListener`) che risponde con `TryGetResponseContent`; fallback `[]` per
      `_framework/blazor.modules.json` (l'SDK "piano" non lo genera) e fallback host-page per le
      route SPA senza estensione. Log di ogni richiesta con prefisso `[Stilo.Office] HTTP`.
- [x] Shim `window.external.sendMessage/receiveMessage` in `wwwroot/index.html` **prima** di
      `blazor.webview.js` (§3.6).
- [x] **Trucco manifest**: `WebViewManager` cerca `{EntryAssembly}.staticwebassets.runtime.json`
      (`StiloOffice...`) ma lo genera solo la RCL → target MSBuild `AdoptRclStaticWebAssetsManifest`
      copia/rinomina `Stilo.Office.Blazor.staticwebassets.runtime.json`. Così arrivano tutte le
      rotte `_content/Stilo.*/*` (CSS + dizionari Maestro, 24 voci).
- [x] `blazor.webview.js` copiato fisicamente in `wwwroot/_framework/` come fallback.
- [x] **Verifica**: UI renderizzata nella finestra Avalonia (`shell=true`, `receive=function`).

### ☑ Fase 3 — Integrazione Stilo (Writer) (rendering COMPLETATO)
- [x] Servizi Stilo registrati in `AppServices.Initialize()` (§3.2, identico a Kodinn).
- [x] Pagina Writer con `StiloEditor` + convertitori `DocxToHtmlConverter`/`PdfToHtmlConverter`.
- [x] Dizionari Maestro risolti via manifest (`StaticContent.Resolver` → `TryServe`).
- [x] CSS Stilo caricati (link in `index.html`, elenco identico a Kodinn).
- [ ] Verifica runtime del correttore (da testare aprendo un documento).

### ☑ Fase 4 — Moduli Calc, Presentazioni, Pdf (rendering COMPLETATO 2026-12-09)
- [x] Calc: `StiloCalc` + `CalcEngine.CreateWithDefaultFunctions()` → ribbon "File Home Insert
      Formulas Data View", Sheet1 renderizzata.
- [x] Presentazioni: `StiloPresentation` + `DefaultTemplate.Create()` → "Welcome to Stilo Presentation".
- [x] Pdf: `StiloPdf` con `Value=null` → ribbon "File Home Organize Edit Annotate Forms View" + zoom.
- [x] **Smoke test automatico**: `MainWindow.LogUiDiagnosticsAsync` clicca la rail e logga lo stato
      di ogni modulo dopo l'avvio → risultato 4/4 `module=true`, `errui=none`.

### ☑ Fase 5 — Template UI tema chiaro moderno (COMPLETATA 2026-12-09 / rivista 2026-12-10)
- [x] Tema chiaro Fluent (`RequestedThemeVariant="Light"`), palette custom in `wwwroot/css/app.css`.
- [x] Home con hero + cards.
- [x] La rail e la home, inizialmente in Blazor, sono state **spostate in Avalonia** (Fase 5bis):
      nella WebView resta solo il contenuto del modulo (`.so-module` + `.so-fill`).

### ☑ Fase 5bis — Chrome nativa Avalonia + sessioni multiple (COMPLETATA 2026-12-10)
- [x] `MainWindow.axaml`: barra alta con **logo Stilo.Office** e **menu Stilo operativo**
      (Nuovo documento…, Apri file…, Associazioni file…, Impostazioni…) + pulsanti `+ Nuovo` / `Apri…`.
- [x] **Rail moduli nativa** (Home/Writer/Calc/Presentazioni/Pdf) con stato evidenziato;
      il click fa `OfficeShellState.ActivateOrCreate(modulo)`.
- [x] **Tab delle sessioni**: più documenti aperti contemporaneamente, tab attiva evidenziata,
      puntino ambra quando il documento è modificato, `×` per chiudere, `+` per aprirne un'altra.
- [x] **Home nativa** (`HomeView`) sovrapposta alla WebView quando non c'è sessione.
- [x] **Wizard "Nuovo documento"** (`NewDocumentWindow`): quattro card modulo + Annulla.
- [x] Stato condiviso `OfficeShellState` in Core (vedi §3.8): le pagine Blazor ricevono la
      `Session` e conservano lo stato in `Session.Document` → cambiare tab non perde nulla.
- [x] **Verifica**: `dotnet build` 0 errori; prova di fumo 4/4 moduli con `fill=735` (altezza
      piena) e `errui=none`; apertura da riga di comando `.md → Writer` e `.csv → Calc` ok.

### ☑ Fase 6 — Gestione file (completata 2026-12-10)
- [x] **Apri/Salva con dialoghi nativi** per OS (`StorageProvider`): apertura dal menu Stilo,
      dalla home e dal pulsante `Apri…`; salvataggio dal callback `OnSave` dei componenti Stilo
      (riuso del file aperto se il formato è compatibile, altrimenti "Salva con nome" nativo).
- [x] **Apertura file da argomenti di riga di comando** (`StiloOffice.exe f.md g.csv` →
      una sessione per file, modulo scelto dall'estensione). Verificata con smoke test.
- [x] **File recenti**: `OfficeRecents` persiste i percorsi in JSON (`%LOCALAPPDATA%/StiloOffice/recenti.json`),
      mostrati nel menu Stilo ("Apri recenti") e nella home nativa ("Aperti di recente").
- [x] **Singola istanza**: `SingleInstance` (mutex + named pipe) inoltra i file di un secondo
      avvio alla finestra già aperta invece di crearne un'altra. (Test visivo a Fase 9.)
- [x] **Rilevamento "modificato" e chiusura con conferma**: `ConfirmSaveWindow` (Salva / Non salvare /
      Annulla) su chiusura tab e sulla chiusura finestra con tab modificati.
- [x] Salvataggio da lato nativo (`SaveSessionAsync`): stesso salvataggio delle pagine Blazor
      (Writer/Calc/Presentations/Pdf) per chiusura tab con modifiche.

### ☑ Fase 6bis — Stampa (rivista 2026-12-10: ora la gestiscono i componenti)
- [x] La stampa della toolbar Avalonia (menu Stampa, pulsante, Ctrl+P, `PrintPreviewWindow`,
      `PrintJob`, rotta `/__stilo-print.pdf`) è stata **rimossa**: troppi bug. Stampa il componente
      (es. Writer con `ShowPrintButton`).
- [x] CSS `@media print` in `wwwroot/css/app.css`: nasconde ribbon, toolbar, righelli, barra di stato
      e riporta il contenuto a tutta larghezza.

### ☐ Fase 7 — Associazioni file (tutti i formati Stilo, §3.4) — implementate 2026-12-10
- [x] **Windows**: registro `HKCU\Software\Classes` per estensione + ProgID `StiloOffice.Document`
      (`shell\open\command` → `"StiloOffice.exe" "%1"`) + `OpenWithProgids` in `FileExts`.
      Per utente, **senza admin**. (`Stilo.Office.App/Systems/FileAssociations.cs`)
- [x] **Linux**: file `~/.local/share/applications/stilo-office.desktop` (con `MimeType=` di tutti
      i formati) + voci in `~/.config/mimeapps.list` ([Default Applications] e [Added Associations],
      merge che non tocca le altre app) + `update-desktop-database` / `update-mime-database`.
- [x] **macOS**: `CFBundleDocumentTypes` nell'`Info.plist` del bundle `.app` (scrittura XML con
      `XDocument`, rimozione/refresh delle nostre voci) + `lsregister -f`. Funziona **solo con il
      bundle .app** (da Fase 8): senza bundle restituisce istruzioni.
- [x] **Gestione dall'UI**: menu Stilo → «Associazioni file…» → finestra Impostazioni con stato
      per estensione, pulsanti **Installa/Rimuovi** e istruzioni specifiche per OS.
- [x] **Apertura**: doppio clic sul file → argomento di riga di comando → modulo giusto (Fase 6).
- [ ] Script di install/disinstall da riga di comando (opzionale, l'UI fa già tutto).
- [ ] Test effettivo del doppio clic su ogni estensione (Fase 9).

### ☐ Fase 8 — Build e packaging per 3 piattaforme
- [ ] Publish self-contained per win-x64, linux-x64, osx-x64/arm64.
- [ ] Icone, metadata, versione.

### ☐ Fase 9 — Test estremi
- [ ] Aprire/salvare ogni formato di §3.4 su ogni OS.
- [ ] Associazioni: doppio clic su ogni estensione apre Stilo Office.

---

## 6. Riferimenti in Kodinn (esempio di integrazione)

| Cosa | File |
|------|------|
| Registrazione servizi Stilo | `Kodinn/MauiProgram.cs` (righe ~228-240) |
| Writer (`StiloEditor`, ribbon, convertitori) | `Kodinn/Components/Pages/CoWork.razor` |
| Calc/Pdf/Presentazioni (`StiloCalc`…) | `Kodinn/Components/Pages/CoWorkOfficeArea.razor` |
| Apri/salva, formati, estensioni | `Kodinn/Kodinn.Framework/Services/Documents/CoWorkDocumentService.cs` |
| Gestione file Calc/Ppt/Pdf | `Kodinn/Kodinn.Framework/Services/Documents/CoWorkOfficeService.cs` |
| Template da file | `Kodinn/Kodinn.Framework/Services/Documents/OfficeTemplates.cs` |
| Versioni pacchetti Stilo | `Kodinn/Kodinn.csproj` (righe 224-234) |

---

## 7. Esecuzione e test

```powershell
dotnet build Stilo.Office.slnx          # build solution (.slnx = formato SDK 11)
dotnet run --project Stilo.Office.App   # avvia l'app
dotnet run --project Stilo.Office.App -- file.md foglio.csv   # apre i file (una tab ciascuno)
```

- I log vanno su stdout: `Host Blazor avviato su http://127.0.0.1:PORTA/`,
  `HTTP GET /... -> status`, `Aperto <percorso> → <modulo>` (aperture da riga di comando) e la
  **diagnosi UI** (dopo ~8 s): attiva ogni modulo tramite `OfficeShellState` e logga lo stato del
  DOM, per esempio
  `h app=774 module=774 fill=735 editor=735 errui=none tree=...`
  (`fill` = altezza del contenitore del modulo, deve coincidere con `module`;
  `errui=none` = nessun errore Blazor). Se la finestra non mostra nulla, leggere questi log.
- In caso di errore fatale la finestra mostra l'eccezione in una pagina HTML di fallback.
- Il server HTTP è solo su `127.0.0.1` (nessuna porta esposta in rete).
- Alla fine della diagnosi la finestra resta sulla home con **4 sessioni aperte nelle tab**:
  è il modo più comodo per vedere subito la chrome nativa.

## 8. Punti aperti / rischi

1. **Implementazione `WebViewManager`**: è il pezzo più delicato (Fase 2). Se blocca, si usa `CheapAvaloniaBlazor` come ripiego o si copia il pattern di Photino.Blazor.
2. **Static web asset dei pacchetti Stilo**: servire `_content/Stilo.*/*` dal WebView è critico per stile e icone (problema noto in Kodinn, vedi commenti `Kodinn.csproj` righe 312-331).
3. **Pronto alla precompilazione**: in Kodinn `Stilo.Documents.dll` va escluso da ReadyToRun (libreria offuscata) — tenerlo a mente in fase di publish (`PublishReadyToRunExclude`).
4. **Motore WebView per OS**: WebView2 (Windows) / WebKitGTK (Linux, da installare sul sistema) / WKWebView (macOS). Su Linux serve il pacchetto di sistema per WebKitGTK.

## 9. Aggiornamenti 2026-12-10 (versione 0.1.0 beta)

- **UI**: tema chiaro con accenti oro, logo ufficiale Stilo, home con card dei moduli e card «Aperti di
  recente» a tutta larghezza, rail con etichette, throbber Stilo (marchio + pennino) dal sito ufficiale.
  Barra del modulo rimossa: il componente riempie la finestra, i messaggi di stato sono un toast.
- **i18n Pkl** (`locales/*.pkl`, `Stilo.Office.Core/I18n/Loc.cs`, PklNet.Core + lettore integrato):
  6 lingue, lingua unica per shell e componenti (Writer: `ILocalizationService`; Calc/Presentazioni/Pdf:
  `StiloText.SetLanguage`). **Wizard di primo avvio** (lingua, associazioni file, riepilogo).
- **Bug risolti**: titolo tab da file aperto nel componente; flag «modificato» fantasma (finestra
  `Settling` di 4 s); home non visibile con sessioni aperte (WebView nativa sopra Avalonia → ora visibile
  solo con sessione attiva); componenti che non si aprivano (parametro `Language` inesistente, Razor non
  lo segnala in compilazione).
- **Versione**: `0.1.0-beta` in `Stilo.Office.App.csproj` → `AppInfo.Version` (home e Impostazioni).
- **File GitHub** (in inglese): `README.md`, `CHANGELOG.md`, `SECURITY.md`, `CONTRIBUTING.md`, `LICENSE` (MIT).
- **Diagnosi UI**: log Blazor su stderr (`Blazor/StderrLogger.cs`); debug remoto WebView2 con
  `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9333`.
