# Changelog

All notable changes to Stilo Office are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Calendar: new native module (Avalonia, no Blazor) – tasks on the left, calendar on the right with Day, Week and Month views, a live current-time line, drag to create, move and resize events, multi-day and all-day bars, repeating events, colors, a mini month and keyboard shortcuts (T, D, W, M, arrows, Ctrl+N).
- Calendar: drag a task from the list onto the calendar to schedule it – drop on the time grid for a date and time (snapped), on the all-day strip or a month cell for a whole day; works for tasks without a date and to reschedule dated ones.
- Calendar: reminders with several lead times per item, snooze, catch-up of reminders missed while the app was closed, a topmost reminder window with buttons to open the linked URL and the attached document (opened in Stilo Office when supported), sound and system notifications (macOS, Linux).
- Calendar: events and tasks can carry a link and a document; data is stored per user and per OS (Windows `%LOCALAPPDATA%`, macOS `~/Library/Application Support`, Linux `$XDG_DATA_HOME`) as one JSON file per month, plus recurring, undated-tasks and settings files; import and export as JSON or iCalendar (.ics); full settings page; all texts in six languages.
- Home: every template now opens its real, fully written document in the editor (all content in English): Business letter, Curriculum Vitae (two-column, navy and gold), Business report, Business presentation (5 slides), Invoice, Monthly budget (with chart), Sales report (formulas and 2 charts), Loan calculator, Letter in PDF and an Organization chart; blank documents for every app.
- Home: "New document" no longer opens a dialog – the home shows the list of apps in place of the templates, with a "← Templates" button; a "Home" back button now sits in the top bar whenever a document is open. The page hides the hero "New document" and "Open file" buttons and has a pill-shaped back button.
- Command line: `--template=<id>` opens a template and `--new` shows the app list.
- Home: new layout – hero over the golden-waves background from the design mockup, then a template gallery (recommended, documents, spreadsheets, presentations, PDF, reports, diagrams, images) with search and drawn thumbnails. All texts in six languages.
- Images: Content-aware scale (seam carving) – shrink or stretch width and height by removing/adding the least important pixel paths, selection protected, all layers and masks follow (menu Image).
- Images: Puppet warp tool – click to drop pins, drag a pin to bend the layer around it (borders stay put), live preview, Alt+click or Delete removes a pin.
- Images: Select and Mask now has 5 views with thumbnails (marching ants, red overlay, on white, on black, mask), edge detection radius for hair/fur, color decontamination and output to selection, layer mask or a new layer with mask.
- Images: Fill tool can fill with a pattern (7 procedural patterns with real thumbnails, scale, optional transparent background).
- Images: drag layers into and out of groups in the Layers panel (a group moves together with its content).
- Images: Grid warp tool (A): drag a 3×3 to 8×8 grid of smooth control points on the active layer with live preview (Enter applies, Esc cancels); respects the selection.
- Images: Text on path – pick a path (and a start distance) in the Text options; each character follows the path direction; stays editable.
- Images: Freehand option in the Pen bar – draw with the mouse and it is fitted to a smooth Bézier subpath.
- Images: Gradient tool (Y) with live preview while dragging, style picker with real thumbnails (linear, radial, angular, reflected, diamond), gradient bar, 8 visual presets, reverse and full stop editor; respects the selection.
- Images: Perspective crop tool (Z) with four draggable corners, perspective thirds grid, dimmed outside area and a live straightened preview with the output size (Enter applies, Esc cancels).
- Images: Image menu › Straighten (rotate by angle, optional crop of empty borders), Match color (statistical transfer from another layer or a file, with strength) and Decontaminate edge colors (removes the halo on semi-transparent edges).
- Images: multi-color gradients (up to 6 stops with opacity; linear, radial, angular, reflected, diamond) as editable layers stored in .sip; engine also paints them into the selection.
- Images: editor Preferences (Edit menu): undo steps, ruler units, grid spacing, rulers/grid/snap on open, default JPEG quality and customizable single-letter tool shortcuts; saved per user.
- Images: combo boxes now show real previews – shapes (outline icon), border styles (sample stroke) and fonts (name drawn in its own typeface).
- Images: Paths panel (new, duplicate, rename, delete; from selection as real Bézier curves; load as selection; fill; stroke) and Ctrl+click with the Pen to add a point on a segment.
- Images: vector mask on a layer from a path, clipping path (outside is transparent in PNG/JPEG/TIFF/ICO/web exports) and editable shape layers (fill, stroke, width) stored in .sip.
- Images: engine curve fitting (Schneider), path measuring and freeform path helpers.
- Images: editable fill layers (solid, linear, radial, pattern) – Layers panel menu "Edit fill…" changes colours, type, angle and scale; stored in .sip.
- Images: link layers (they move together with the Move tool) and layer comps (save/apply/delete visibility and opacity states); both stored in .sip.
- Images: Export for web (PNG/JPEG/GIF, JPEG quality, maximum width, live size estimate) and Batch process (convert/resize many files to a folder).
- Images: Navigator panel (thumbnail with the visible area; click or drag to move the view).
- Images: Info panel with histogram (luminosity, RGB or single channel), statistics (count, mean, median, std. dev.; selection only when one exists), pixel position and colour under the cursor, size and resolution.
- Images: Align and distribute layers (left, centre, right, top, middle, bottom; distribute horizontally or vertically) and Delete selected layers, on the multi-selection of the Layers panel.
- Images: TIFF read and write (8 bit grey/RGB/RGBA, uncompressed or PackBits, resolution stored).
- Images: resolution (DPI) stored in PNG (pHYs), JPEG (JFIF) and TIFF files; saved selections are stored in .sip files.
- Images: custom paper size in Print; ruler units in px, cm or inches (View menu).
- Images: document resolution (DPI) is stored in .sip files; Resize starts from it and saves the chosen value, Print uses it as the initial resolution.
- Images: automated engine tests (`Stilo.Office.Images.Tests`, xUnit): layers, undo/redo, canvas resize, file round-trips (PNG/BMP/PSD/SIP), mask operations.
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
- Images: toolbar icons redrawn as one consistent two-tone set on a fixed 24 px grid (outline + gold fill now line up), including new Pen, Magic eraser, Clone stamp, Gradient and Perspective crop icons.
- Version bumped to 0.1.14-beta (shown in About, under Settings > General); Stilo.Calc 1.2.2, Editor 1.4.4, Pdf 1.1.2, Theme 1.2.3.
- Images: printing goes straight to the system printer (printer picker, copies, real paper size) instead of generating a PDF; PDF is only for "Save as PDF" and non-Windows systems.
- Images: color swatches in layer effects (and gradient end colors) open the full color picker panel (S/B square, hue, RGB, hex, swatches).
- Images: Select and Mask window renamed and extended (views, edge detection, output); the layer-move drag in the Layers panel now re-parents into groups.
- Images: undo history is now configurable (Preferences) instead of a fixed 40 steps.
- Images: `Stilo.Office.Images` engine published as a NuGet package (0.1.36 – 0.1.43) and consumed by the app; Stilo.Documents updated to 1.5.1.
- Installers: every build is repacked as a new Velopack version (0.1.11 – 0.1.13-beta) and installed over the previous one.
- Updated to Stilo.Documents 1.4.0 and Stilo.Diagrams 1.1.1.

### Fixed
- Presentations: the ribbon title no longer says "Welcome to Stilo Presentation" for every deck; it shows the file or template name (Stilo.Presentation 1.2.2, `FileName` parameter).`n- Images: history entries for warp, puppet warp, select and mask, content-aware scale and fill pattern are translated in all six languages (1267 locale keys per language, none missing).
- Images: Straighten no longer leaves a transparent corner pixel (crops 2 px inside the rotated frame); selection-to-path no longer reads staircase edges as corners.
- Images: tool icons no longer drift between outline and gold fill (fixed 24 px grid).
- Documents: the Writer, Pdf and Slide pages were checked after the CSS/mount fixes and open correctly.
- Images: history entries for shape layers, vector masks, gradients, match color, straighten, decontaminate, perspective crop, layer comps and links now have translated names in all languages.
- Images: undo right after leaving Quick mask now restores the selection you had before entering it (it used to end with no selection).
- Images: the 12 blend modes, the quick filters and Move up/down layer labels were missing from the Italian locale (raw keys shown); added to it.pkl (1056 keys in all six languages).
- Settings: mcp.json, recenti.json, lingua.txt, setup.done and the MCP audit log now live in %LOCALAPPDATA%\StiloOffice.Data (outside the Velopack install folder) so updates no longer wipe them; existing files are migrated on first use.
- Installers: component CSS/JS (`_content/Stilo.*`) is now copied into the published `wwwroot`, so the installed app is styled correctly (it was unstyled outside the dev machine).
- Writer, Calc, Pdf, Slides, Diagrams: the document component is mounted only after the file is loaded (no more crash/blur when opening large files).
- Calc: opening a large xlsx no longer leaves the sheet blurred under "Please wait" with an unrecoverable Blazor error; the sheet is mounted only after the file is loaded (fix also in Stilo.Calc 1.2.2).
- Images: keyboard shortcuts (Ctrl+V etc.) now work whichever control has focus.
- Images: resizing no longer crashes when a selection was active (stale marching-ants state); resize errors are shown on screen; resize keeps adjustment layers, clipping and text data; the left toolbox scrolls instead of overflowing its background.

## [0.1.0-beta] - 2026-12-10

First beta release.

### Added
- Suite with four modules in a single executable: **Writer**, **Calc**, **Presentations**, **Pdf** (Stilo components hosted in a Blazor WebView inside Avalonia).
- Tabs for multiple open documents, unsaved-changes indicator, save confirmation, recent files.
- Native home with module cards and a "Recently opened" card.
- Light theme with gold accents, the official Stilo logo and new icons.
- **i18n in Pkl** (PklNet) with 6 languages: English, Italiano, FranÃ§ais, Deutsch, EspaÃ±ol, PortuguÃªs; the language is shared by the shell and the components.
- **Setup wizard** on first run (language, file associations, summary), available from Help and Settings.
- File associations for Windows, Linux and macOS.
- Stilo loading throbber (the mark and a writing pen), as on the official website.
- Version shown on the home page and in Settings.

### Changed
- The module bar was removed: the component now fills the whole window, and status messages appear in a toast at the bottom right.

### Fixed
- You can go from the home page back to open documents and vice versa without closing tabs (the native WebView was covering the home page).
- Components failed to open because of a non-existent `Language` parameter; the language now goes through the Stilo localization services.
- Printing from Writer no longer includes rulers and toolbars.

### Removed
- Print and print preview from the Avalonia toolbar: printing is handled by the components.

[Unreleased]: https://github.com/francescopaolopassaro/Stilo.Office/compare/v0.1.0-beta...HEAD
[0.1.0-beta]: https://github.com/francescopaolopassaro/Stilo.Office/releases/tag/v0.1.0-beta
