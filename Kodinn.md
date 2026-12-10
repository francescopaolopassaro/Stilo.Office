# Stilo Office — Memoria di Progetto

## Identità
- **Nome**: Stilo Office — suite office (Writer, Calc, Presentazioni, Pdf) in un solo eseguibile
- **Versione**: 0.1.0 beta (`<Version>0.1.0-beta</Version>` in `Stilo.Office.App.csproj`, letta da `AppInfo.Version`)
- **Stack**: .NET 11 · Avalonia 12 · Blazor in `NativeWebView` (WebView2 / WebKitGTK / WKWebView) · componenti Stilo (NuGet, MIT)
- **Autore**: Passaro Francesco Paolo — licenza MIT
- **Sponsor/slogan (mai tradotti)**: «Elegance in Writing» · «Where technology meets the art of creation»
- **Repository**: https://github.com/francescopaolopassaro/Stilo.Office (remote `origin` già impostato, ramo `main`)
- **Documenti di dettaglio**: `FASI-PROGETTO.md` (fasi, protocollo WebView, architettura), `README.md`, `CHANGELOG.md`

## Architettura
| Progetto | Ruolo |
|---|---|
| `Stilo.Office.App` | Eseguibile Avalonia: finestra, home, wizard, impostazioni, host Blazor (server HTTP solo su 127.0.0.1), associazioni file, `locales/*.pkl` |
| `Stilo.Office.Blazor` | Razor Class Library: `OfficeLayout` + pagine `Writer/Calc/Presentations/Pdf` (`[Parameter] OfficeSession`) |
| `Stilo.Office.Core` | Stato condiviso (`OfficeShellState`, sessioni), `Loc` (i18n), `AppInfo`, `OfficeSetup`, `NativeBridge`, `OfficeRecents` |

- La **chrome è nativa Avalonia** (barra, rail, tab, home); dentro la WebView vive solo il modulo della sessione attiva.
- Lo stato del documento sta in `OfficeSession.Document`: cambiare tab non perde il contenuto.

## i18n (Pkl)
- Testi in `Stilo.Office.App/locales/`: `Locale.pkl` (schema) + `en,it,fr,de,es,pt.pkl` (`strings` = Mapping chiave→testo, segnaposto `{0}`).
- `Loc` (Core): valuta con **PklNet.Core** se la CLI `pkl` è nel PATH/`PKL_EXEC`, altrimenti lettore integrato dello stesso formato. `STILO_I18N_PKL=0` forza il lettore integrato.
- XAML: `{sys:T chiave}` (`TExtension`, binding all'indicizzatore di `Loc`); C#: `Loc.T("chiave", args)`.
- **Una sola lingua per tutto**: la shell la imposta, `OfficeLayout` la propaga ai componenti: Writer → `ILocalizationService.SetLanguage(codice)`; Calc/Presentazioni/Pdf → `Stilo.Theme.Localization.StiloText.SetLanguage(codice)`. I componenti sono ricreati al cambio lingua (`@key` con il codice). I selettori lingua dei componenti sono nascosti.
- La lingua si sceglie nella **procedura guidata** (primo avvio, `SetupWizardWindow`; richiamabile da Aiuto e Impostazioni), mai nella toolbar.
- I generatori dei `.pkl` usano i testi del sito stilo.digitalsolutions.it (`StiloSiteCatalog*.cs`, ordine lingue en, it, fr, de, es, pt).

## Lezioni apprese (non dimenticarle)
- **Parametri inesistenti sui componenti Stilo**: Razor NON dà errore in compilazione, ma a runtime il componente non si apre ("errore non recuperabile"). `StiloEditor` e `StiloCalc` non hanno `Language`. Per vedere l'errore: avviare con `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9333` e leggere la console della pagina via CDP; sono attivi anche i log Blazor su stderr (`StderrLogger`).
- **`NativeWebView` è nativo**: si disegna sopra i controlli Avalonia. La home si mostra solo se `!HasActiveSession` e la WebView è visibile solo con `HasActiveSession`.
- **Flag "modificato"**: i componenti emettono eventi di cambio al montaggio; le pagine li ignorano nei primi 4 s (`Settling`).
- **Titolo tab da file aperto nel componente**: JS (`soWatchFiles` in `index.html`) → `OfficeLayout.FileChosen` aggiorna `Session.Title`.
- **Stampa**: gestita dai componenti (la stampa Avalonia è stata rimossa). `@media print` in `app.css` nasconde ribbon, righelli, toolbar.
- Una barra del modulo non esiste più: il componente riempie la finestra; i messaggi di stato sono un toast (`.so-toast`).

## Regole per questo repository
- **Mai `git commit`/push/amend/rebase/merge/tag**: prepara e verifica, il commit lo fa l'utente.
- **Tema sempre chiaro**, accento oro (`#9C7434` → `#E6C983`); mai sfondi scuri.
- Ogni testo visibile passa da `locales/*.pkl` (`Loc.T` / `{sys:T}`): nessuna stringa fissa; aggiungi la chiave in **tutte** le lingue.
- I file GitHub (`README`, `CHANGELOG`, `SECURITY`, `CONTRIBUTING`, `LICENSE`) sono **in inglese**.
- Prima di dichiarare finito: `dotnet build Stilo.Office.slnx` reale; dichiara ciò che non hai verificato (es. la CLI `pkl` non è stata provata, le associazioni file sul doppio clic non sono testate).
- Non passare ai componenti Stilo parametri non verificati; non lasciare processi `StiloOffice.exe` di prova aperti (bloccano la build).

## Stato Git (aggiornato 2026-12-10, punto di ripartenza)
- Repo locale inizializzato (`git init -b main`), `.gitignore` creato, `git add -A` fatto, **commit locale `8dc18a7 First Commit`** (intatto).
- Il **push è stato rifiutato**: su GitHub esiste `7fdc69b Initial commit` (solo `.gitignore` e `LICENSE`, creati alla nascita del repo), con storia **non collegata** alla locale.
- **Da fare dall'utente** (Claude non esegue commit/push/merge/rebase): strada A consigliata
  `git pull origin main --allow-unrelated-histories` → in conflitto tenere i propri `.gitignore` e `LICENSE` (`git checkout --ours ...`, `git add`, `git commit`) → `git push -u origin main`. Poi creare tag/release `v0.1.0-beta` (i link del `CHANGELOG.md` puntano a `compare/v0.1.0-beta...HEAD` e `releases/tag/v0.1.0-beta`).
- Avvisi LF→CRLF di git su Windows: innocui (opzionale `.gitattributes` con `* text=auto`).

## Roadmap
### ✅ Fatto (0.1.0 beta)
- [x] Quattro moduli, tab multiple, file recenti, associazioni file (Win/Linux/macOS)
- [x] Tema chiaro oro, logo ufficiale, home con card e recenti, throbber Stilo
- [x] i18n Pkl in 6 lingue + wizard di primo avvio
- [x] Versione 0.1.0 beta, file GitHub in inglese (README, CHANGELOG, SECURITY, CONTRIBUTING, LICENSE MIT), repo agganciato a GitHub

### 🔜 Da fare
- [ ] Completare il push su GitHub (vedi «Stato Git») e creare la release `v0.1.0-beta`
- [ ] Provare a mano home ↔ moduli (WebView nascosta/visibile: rischio di pagina bianca al ritorno), flag «modificato», apertura di Calc/Presentazioni/Pdf
- [ ] Verificare Calc/Presentazioni/Pdf dopo il fix della lingua e che i loro menu siano tradotti
- [ ] Provare la valutazione con la CLI `pkl` reale
- [ ] Tradurre i messaggi di `FileAssociations.cs` e togliere le chiavi `preview.*` inutilizzate
- [ ] Icona `.ico` dell'eseguibile
- [ ] Fase 8 (packaging 3 piattaforme) e Fase 9 (test estremi) di `FASI-PROGETTO.md`
