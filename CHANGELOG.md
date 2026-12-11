# Changelog

All notable changes to Stilo Office are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- **Diagrams** module (violet accent): Visio files (VSDX, VSD, VDX), Mermaid scripts and Stilo diagrams (SDI), with a gold file-type icon and file associations.
- Home card, rail button and "New document" entry for Diagrams, in all six languages.

### Changed
- Updated to Stilo.Documents 1.4.0 and Stilo.Diagrams 1.1.1.

## [0.1.0-beta] - 2026-12-10

First beta release.

### Added
- Suite with four modules in a single executable: **Writer**, **Calc**, **Presentations**, **Pdf** (Stilo components hosted in a Blazor WebView inside Avalonia).
- Tabs for multiple open documents, unsaved-changes indicator, save confirmation, recent files.
- Native home with module cards and a "Recently opened" card.
- Light theme with gold accents, the official Stilo logo and new icons.
- **i18n in Pkl** (PklNet) with 6 languages: English, Italiano, Français, Deutsch, Español, Português; the language is shared by the shell and the components.
- **Setup wizard** on first run (language, file associations, summary), available from Help and Settings.
- File associations for Windows, Linux and macOS.
- Stilo loading throbber (the mark and a writing pen), as on the official website.
- Version shown on the home page and in Settings.

### Changed
- The module bar was removed: the component now fills the whole window, and status messages appear in a toast at the bottom right.

### Fixed
- The tab title now follows a file opened from inside a component (it no longer stays "Untitled").
- Freshly opened documents are no longer flagged as modified when the user has not touched them.
- You can go from the home page back to open documents and vice versa without closing tabs (the native WebView was covering the home page).
- Components failed to open because of a non-existent `Language` parameter; the language now goes through the Stilo localization services.
- Printing from Writer no longer includes rulers and toolbars.

### Removed
- Print and print preview from the Avalonia toolbar: printing is handled by the components.

[Unreleased]: https://github.com/francescopaolopassaro/Stilo.Office/compare/v0.1.0-beta...HEAD
[0.1.0-beta]: https://github.com/francescopaolopassaro/Stilo.Office/releases/tag/v0.1.0-beta
