# Contributing to Stilo Office

Thanks for your interest! Stilo Office is in beta, and every contribution — bugs, ideas, translations, code — is welcome.

## Reporting a bug or suggesting a feature

1. Search the [existing issues](https://github.com/francescopaolopassaro/Stilo.Office/issues) to avoid duplicates.
2. Open a [new issue](https://github.com/francescopaolopassaro/Stilo.Office/issues/new) with: the version (shown on the home page and in Settings), operating system, steps to reproduce, expected and actual result. If needed, attach a sample file **without confidential data**.
3. For security problems **do not** use issues: see [SECURITY.md](SECURITY.md).

## Setting up

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- Windows: WebView2 Runtime · Linux: WebKitGTK · macOS: no extra requirements

```powershell
dotnet build Stilo.Office.slnx
dotnet run --project Stilo.Office.App
```

## Workflow

1. [Fork the repository](https://github.com/francescopaolopassaro/Stilo.Office/fork) and create a dedicated branch (`feat/...`, `fix/...`, `docs/...`).
2. Keep changes small and focused: one pull request, one topic.
3. Make sure the solution builds without errors and manually try what you touched (open/save a file, switch language, go from Home to a module).
4. Open the pull request describing **what** changes and **why**, with screenshots if relevant.

### Commit messages

Use conventional commits: `type(scope): message`.
Types: `feat`, `fix`, `docs`, `chore`, `refactor`, `test`. Scopes: `app`, `blazor`, `core`, `i18n`, `ui`.

## Code guidelines

- **No hard-coded user-visible strings**: every text goes through `locales/*.pkl` (`Loc.T("key")` in C#, `{sys:T key}` in XAML). Add the key to **all** languages.
- **Always a light theme**: no dark backgrounds; gold accent (`#9C7434` → `#E6C983`).
- Follow the existing style: namespaces by folder, one type per file, `Async` suffix for async methods.
- Blazor pages in `Stilo.Office.Blazor/Pages` must not pass parameters that do not exist on the Stilo components: Razor does not flag them at compile time, and at runtime the component fails to open.
- The WebView is a native control and draws above Avalonia controls: keep that in mind when adding overlays.

## Translations

To add or fix a language, edit the files in `Stilo.Office.App/locales/`:

1. Copy `en.pkl` to `<code>.pkl` (e.g. `nl.pkl`).
2. Set `code` and `name` and translate the values (not the keys); keep the `{0}`, `{1}` placeholders.
3. Brand slogans (**Elegance in Writing**, **Where technology meets the art of creation**) are never translated.

## License

By contributing, you agree that your work is released under the project's [MIT](LICENSE) license.
