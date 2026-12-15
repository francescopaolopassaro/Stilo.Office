# Changelog

All notable changes to Stilo Office are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Images: Paint-style brush menu (Brush, Calligraphy nib, Fountain pen, Airbrush, Oil, Pastel, Marker, Natural pencil, Watercolor) with stroke previews, plus Grain and Flow in the tip options.
- Images: magic eraser (click to erase similar pixels, contiguous or global) and Remove background (Layer menu, options bar, and Adjust dialog with preview; gradient backgrounds, soft edge, colour decontamination).
- Images: eyedropper sets the primary colour on left click and the secondary colour on right click.
- Images: shapes gallery in the options bar and eight new shapes (right triangle, trapezoid, arrows left/up/down, callout, plus, octagon).
- Stilo.Calc / Presentation / Pdf: font name selection next to font size (Calc ribbon + format dialog + XLSX, Presentation ribbon, Pdf text dialog).
- MCP: built-in MCP server (Streamable HTTP on 127.0.0.1, official SDK) so AI assistants can drive Stilo Office — document management plus a full Images toolset (layers, filters, selections, drawing, resize, save). Bearer token, per-category permissions (off/ask/allow), allowed folders, per-tool switches, confirmation dialog and call log, all managed from Settings > MCP.
- CI/CD: GitHub Actions workflows `ci.yml` (build on Windows/Linux/macOS) and `release.yml` (Velopack installers published to a GitHub Release on `v*` tags).
- Installers: `deploy/pack-installers.ps1` builds Velopack packages (Windows Setup.exe/portable, Linux AppImage, macOS .app) and can publish them to GitHub Releases; the app calls `VelopackApp.Run()` at startup.
- Images: CMYK proof (ink limit, black generation, dot gain), CMYK separations and color match (Lab mean transfer).
- Images: Select and Mask (refine edge: smooth, shift edge, feather, contrast with live preview).
- Images: quick mask (Q, paint a selection with brush/eraser) and Transform selection (scale, rotate, move the selection only).
- Images: layer groups (multi-select with Ctrl/Shift in Layers panel, Group/Ungroup, Ctrl+G), free transform on groups; print/preview buttons in the top bar; smarter print layout (auto orientation, more paper sizes, same-as-image, quality hint).
- Images: print (Ctrl+P) with page preview, paper/orientation/margins/fit, sent to the system printer as PDF or saved as PDF; Move tool, Select layer pixels now work on layer groups.
- Images: smart filters (filters on a smart object stay editable/removable and follow its transform), and the history brush source is saved in the .sip.
- Images: path edits are now part of undo/redo; smart objects survive canvas resize.
- Images: free transform skew, distort and perspective (4-corner homography), also on smart objects.
- Images: brush tips (round/square/diamond/cross/star, angle, roundness, spacing, scatter, size/opacity jitter) and the History Brush with a settable source.
- Images: smart objects (non-destructive free transform from the original, saved in .sip) with Convert/Rasterize in the Layer menu.
- Images: fill layers (solid color, linear/radial gradient, pattern) from Layer > New adjustment layer.
- **Images** module (gold accent): native Avalonia image editor (no WebView) with layers, brush/pencil/eraser/fill/eyedropper/shapes, filters, rotate/flip/resize, undo/redo. Opens and saves PNG, JPEG, BMP, GIF, PSD (with layers) and the layered `.sip` format; TGA is open-only. File associations and rail/home/new-document entries included.
- New standalone project `Stilo.Office.Images` holding all image logic (no dependency on Stilo Office or Avalonia); `Stilo.Office.App` contains UI only.
- Images: selections (rectangle, magic wand with tolerance/contiguous/all-layers, add/subtract/intersect with Shift/Alt, marching ants, invert/crop/fill/clear), Move and Crop tools, cut/copy/copy-merged/paste as new layer, layer copy/paste across documents, layer-via-copy/cut, flip/clear/merge-visible, flatten, trim, canvas size.
- Images: 25 parametric adjustments and filters with live preview (brightness/contrast, levels, exposure, shadows/highlights, hue/saturation, vibrance, color balance, temperature, photo filter, black and white, threshold, posterize, solarize, invert, auto contrast/levels, blur, unsharp mask, noise, pixelate, emboss, edges, vignette) that respect selection and transparency lock.
- Images: layer styles (drop shadow, inner shadow, outer/inner glow, color overlay, stroke) with live preview, stored in `.sip`.
- Images: layer masks (reveal/hide all or selection, paint/erase on mask, invert, apply, enable/disable, view), full Resize dialog (px/%/cm/mm/in, ppi, Nearest/Bilinear/Bicubic/Lanczos), `.ico` read/write, PSD text layers editable, inline text editing with rich options.
- Images: selection tools (rectangle/ellipse/polygon/star shapes flyout, freehand and polygonal lasso, expand/contract/feather/smooth/border, grow, similar, color range, layer pixels, save/load selection), improved magic wand.
- Images: clipboard copy/paste as PNG with transparency (also with other apps), pasted images enlarge the canvas when needed.
- Images: Curves (master and R/G/B, histogram, presets), Free transform (scale, rotate, skew, flip, move) and non-destructive adjustment layers with mask, stored in `.sip`.
- Images: 57 more filters and adjustments (blurs, distortions, pixelate, render, sharpen, stylize, channel mixer, replace color, equalize, and more), all localized.
- Images: Liquify (push, twirl, bloat, pucker, reconstruct) and Channels (select from channel, channel to layer, swap channels, luminosity as transparency).
- Images: clipping masks, group opacity and blend mode now applied, deleting a group deletes its children, content-aware fill (patch-based).
- Images: retouch tools (clone stamp, healing brush, smudge, blur, sharpen, dodge, burn, sponge, red eye) in a toolbox flyout; Alt+click sets the clone source.
- Images: blur gallery (lens, shape, smart, tilt-shift, iris, field, spin), lens correction, selective color, color looks, HDR toning, solarize, lighting effects and more (18 new filters/adjustments).
- Images: interactive free transform on canvas (Ctrl+T): scale handles, rotate outside corners, move, Shift proportional, Alt from center; the numeric dialog remains as "Numeric transform".
- Images: Select Subject and Select Sky (automatic), image modes (indexed color with median cut and dithering, bitmap, grayscale, Lab lightness).
- Images: rulers, guides (drag from the rulers; Ctrl+drag with Move tool to move/remove), grid and snapping in the new View menu.
- Images: Pen tool and paths (bezier anchors with handles, close, smooth/corner, fill, stroke, path to selection, selection to path), paths saved in `.sip`.
- Images: toolbars reorganized: painting tools in a short left toolbox, selection/move/crop/text/shape/pan in a horizontal strip under the menu (no more scrolling toolbox).
- **Diagrams** module (violet accent): Visio files (VSDX, VSD, VDX), Mermaid scripts and Stilo diagrams (SDI), with a gold file-type icon and file associations.
- Home card, rail button and "New document" entry for Diagrams, in all six languages.

### Changed
- Images: printing goes straight to the system printer (printer picker, copies, real paper size) instead of generating a PDF; PDF is only for "Save as PDF" and non-Windows systems.
- Images: color swatches in layer effects (and gradient end colors) open the full color picker panel (S/B square, hue, RGB, hex, swatches).
- Updated to Stilo.Documents 1.4.0 and Stilo.Diagrams 1.1.1.

### Fixed
- Images: keyboard shortcuts (Ctrl+V etc.) now work whichever control has focus.
- Images: resizing no longer crashes when a selection was active (stale marching-ants state); resize errors are shown on screen; resize keeps adjustment layers, clipping and text data; the left toolbox scrolls instead of overflowing its background.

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
