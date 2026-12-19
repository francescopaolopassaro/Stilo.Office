> **Obsoleto**: questo elenco non è più aggiornato (stima ~118/670 funzioni, segna come mancanti cose che esistono). Lo stato reale del lavoro sul modulo Immagini è in `15122026.md`.

# Funzioni del modulo Immagini rispetto a PhotoCraft

Elenco completo delle voci di menu di PhotoCraft (673 comandi, `crates/ui-egui/src/menu_catalog.rs`) con lo stato in Stilo Office.
`[x]` = presente (anche con nome diverso), `[ ]` = da fare. Il conteggio è indicativo: il confronto usa i nomi inglesi dei comandi.

**Presenti: 118 / 670**

### File (9 / 55)

- [x] New…
- [x] Open…
- [x] Open As…
- [ ] Open as Smart Object…
- [ ] Open EXR Parts…
- [x] Close
- [ ] Close All
- [ ] Close Others
- [x] Save
- [x] Save As…
- [x] Save a Copy…
- [ ] Revert
- [ ] Share
- [ ] Place Embedded…
- [ ] Place Linked…
- [ ] Package…
- [ ] File Info…
- [ ] Print…
- [ ] Print One Copy
- [ ] Exit


#### File › Export

- [x] Quick Export as PNG
- [x] Export As…
- [ ] Export Preferences…
- [ ] Save for Web (Legacy)…
- [ ] Artboards to Files…
- [ ] Artboards to PDF…
- [ ] Layer Comps to Files…
- [ ] Layers to Files…
- [ ] Color Lookup Tables…
- [ ] Data Sets as Files…
- [ ] Paths to Illustrator…
- [ ] Render Video…

#### File › Generate

- [ ] Image Assets

#### File › Automate

- [ ] Batch…
- [ ] Create Droplet…
- [ ] Crop and Straighten Photos
- [ ] Contact Sheet II…
- [ ] Conditional Mode Change…
- [ ] Fit Image…
- [ ] Lens Correction…
- [ ] Merge to HDR Pro…
- [ ] Photomerge…

#### File › Scripts

- [ ] Image Processor…
- [ ] Delete All Empty Layers
- [ ] Flatten All Layer Effects
- [ ] Flatten All Masks
- [ ] Script Events Manager…
- [ ] Load Files into Stack…
- [ ] Load Multiple DICOM Files…
- [ ] Statistics…
- [ ] Browse…

#### File › Import

- [ ] Variable Data Sets…
- [ ] Video Frames to Layers…
- [ ] Notes…
- [ ] WIA Support…

### Edit (16 / 74)

- [x] Undo
- [x] Redo
- [ ] Toggle Last State
- [ ] Fade…
- [x] Cut
- [x] Copy
- [ ] Copy Merged
- [x] Paste
- [x] Clear
- [ ] Search…
- [ ] Check Spelling…
- [ ] Find and Replace Text…
- [x] Fill…
- [x] Stroke…
- [ ] Content-Aware Fill…
- [ ] Content-Aware Scale
- [ ] Puppet Warp
- [ ] Perspective Warp
- [x] Free Transform
- [ ] Auto-Align Layers…
- [ ] Auto-Blend Layers…
- [ ] Define Brush Preset…
- [ ] Define Pattern…
- [ ] Define Custom Shape…
- [ ] Color Settings…
- [ ] Assign Profile…
- [ ] Convert to Profile…
- [ ] Keyboard Shortcuts…
- [ ] Menus…
- [ ] Toolbar…


#### Edit › Paste Special

- [ ] Paste in Place
- [ ] Paste Into
- [ ] Paste Outside

#### Edit › Transform

- [ ] Again
- [ ] Scale
- [ ] Rotate
- [ ] Skew
- [ ] Distort
- [ ] Perspective
- [ ] Warp
- [ ] Split Warp Horizontally
- [ ] Split Warp Vertically
- [ ] Split Warp Crosswise
- [ ] Remove Warp Split
- [x] Rotate 180°
- [x] Rotate 90° Clockwise
- [x] Rotate 90° Counter Clockwise
- [x] Flip Horizontal
- [x] Flip Vertical

#### Edit › Purge

- [x] Undo
- [ ] Clipboard
- [ ] Histories
- [ ] Video Cache
- [x] All

#### Edit › Presets

- [ ] Preset Manager…
- [ ] Migrate Presets

#### Edit › Preferences

- [ ] General…
- [ ] AI Integrations…
- [ ] Interface…
- [ ] Workspace…
- [ ] Tools…
- [ ] History Log…
- [ ] File Handling…
- [ ] Export…
- [ ] Performance…
- [ ] Scratch Disks…
- [ ] Cursors…
- [ ] Transparency & Gamut…
- [ ] Units & Rulers…
- [ ] Guides, Grid & Slices…
- [ ] Plugins…
- [ ] Type…
- [ ] Enhanced Controls…
- [ ] RAW Defaults…

### Image (23 / 60)


#### Image › Mode

- [ ] Bitmap
- [ ] Grayscale
- [x] Duotone
- [ ] Indexed Color
- [ ] RGB Color
- [ ] CMYK Color
- [ ] Lab Color
- [ ] Multichannel
- [ ] 8 Bits/Channel
- [ ] 16 Bits/Channel
- [ ] 32 Bits/Channel
- [ ] Color Table…

#### Image › Adjustments

- [x] Brightness/Contrast…
- [x] Levels…
- [x] Curves…
- [x] Exposure…
- [x] Vibrance…
- [x] Hue/Saturation…
- [x] Color Balance…
- [x] Black & White…
- [x] Photo Filter…
- [ ] Channel Mixer…
- [ ] Color Lookup…
- [x] Invert
- [x] Posterize…
- [x] Threshold…
- [x] Gradient Map…
- [ ] Selective Color…
- [x] Shadows/Highlights…
- [ ] HDR Toning…
- [x] Desaturate
- [ ] Match Color…
- [ ] Replace Color…
- [ ] Equalize
- [x] Auto Tone
- [x] Auto Contrast
- [x] Auto Color
- [x] Image Size…
- [x] Canvas Size…
- [x] Crop
- [ ] Trim…
- [x] Reveal All
- [ ] Duplicate…
- [ ] Apply Image…
- [ ] Calculations…
- [ ] Apply Data Set…
- [ ] Trap…


#### Image › Image Rotation

- [ ] 180°
- [ ] 90° Clockwise
- [ ] 90° Counter Clockwise
- [ ] Arbitrary…
- [ ] Flip Canvas Horizontal
- [ ] Flip Canvas Vertical

#### Image › Variables

- [ ] Define…
- [ ] Data Sets…

#### Image › Analysis › Select Data Points

- [ ] Custom…

#### Image › Analysis

- [ ] Record Measurements
- [ ] Ruler Tool
- [ ] Count Tool
- [ ] Place Scale Marker…

### Layer (43 / 165)


#### Layer › New

- [ ] Layer…
- [ ] Layer from Background…
- [ ] Background from Layer
- [ ] Group…
- [ ] Group from Layers…
- [ ] Artboard…
- [ ] Artboard from Group
- [ ] Artboard from Layers…
- [ ] Frame from Layers…
- [ ] Convert to Frame
- [ ] Layer Via Copy
- [ ] Layer Via Cut
- [ ] Copy CSS
- [ ] Copy SVG
- [x] Duplicate Layer…
- [x] Quick Export as PNG
- [x] Export As…
- [x] Rename Layer…
- [ ] Layer Content Options…
- [ ] Mask All Objects
- [ ] Create Clipping Mask
- [ ] New Layer Based Slice
- [x] Group Layers
- [ ] Ungroup Layers
- [ ] Hide Layers
- [ ] Lock Layers…
- [ ] Link Layers
- [ ] Select Linked Layers
- [ ] Merge Layers
- [x] Merge Visible
- [x] Flatten Image


#### Layer › Delete

- [ ] Layer
- [ ] Hidden Layers

#### Layer › Layer Style

- [x] Blending Options…
- [x] Bevel & Emboss…
- [x] Stroke…
- [x] Inner Shadow…
- [x] Inner Glow…
- [x] Satin…
- [x] Color Overlay…
- [x] Gradient Overlay…
- [x] Pattern Overlay…
- [x] Outer Glow…
- [x] Drop Shadow…
- [x] Copy Layer Style
- [x] Paste Layer Style
- [x] Clear Layer Style
- [ ] Global Light…
- [ ] Create Layer
- [ ] Hide All Effects
- [ ] Scale Effects…

#### Layer › Smart Filter

- [ ] Disable Smart Filters
- [ ] Delete Filter Mask
- [ ] Disable Filter Mask
- [x] Blending Options…
- [ ] Clear Smart Filters

#### Layer › New Fill Layer

- [ ] Solid Color…
- [ ] Gradient…
- [ ] Pattern…

#### Layer › New Adjustment Layer

- [x] Brightness/Contrast…
- [x] Levels…
- [x] Curves…
- [x] Exposure…
- [x] Vibrance…
- [x] Hue/Saturation…
- [x] Color Balance…
- [x] Black & White…
- [x] Photo Filter…
- [ ] Channel Mixer…
- [ ] Color Lookup…
- [ ] Invert…
- [x] Posterize…
- [x] Threshold…
- [x] Gradient Map…
- [ ] Selective Color…

#### Layer › Layer Mask

- [x] Reveal All
- [x] Hide All
- [x] Reveal Selection
- [x] Hide Selection
- [ ] From Transparency
- [x] Delete
- [ ] Apply
- [ ] Enable Layer Mask
- [ ] Link Layer Mask

#### Layer › Vector Mask

- [x] Reveal All
- [x] Hide All
- [ ] Current Path
- [x] Delete
- [ ] Enable Vector Mask
- [ ] Link Vector Mask

#### Layer › Smart Objects

- [ ] Convert to Smart Object
- [ ] New Smart Object via Copy
- [ ] Reveal in Finder
- [ ] Update Modified Content
- [ ] Update All Modified Content
- [ ] Edit Contents
- [ ] Reset Transform
- [ ] Relink to File…
- [ ] Replace Contents…
- [ ] Export Contents…
- [ ] Embed Linked
- [ ] Embed All Linked
- [ ] Convert to Linked…
- [ ] Convert to Layers
- [ ] Rasterize

#### Layer › Smart Objects › Stack Mode

- [ ] None
- [ ] Entropy
- [ ] Kurtosis
- [ ] Maximum
- [ ] Mean
- [ ] Median
- [ ] Minimum
- [ ] Range
- [ ] Skewness
- [ ] Standard Deviation
- [ ] Summation
- [ ] Variance

#### Layer › Video Layers

- [ ] New Blank Video Layer
- [ ] New Video Layer from File…
- [ ] Insert Blank Frame
- [ ] Duplicate Frame
- [ ] Delete Frame
- [ ] Replace Footage…
- [ ] Interpret Footage…
- [ ] Show Altered Video
- [ ] Restore Frame
- [ ] Restore All Frames
- [ ] Reload Frame
- [ ] Rasterize

#### Layer › Rasterize

- [ ] Type
- [ ] Shape
- [ ] Fill Content
- [ ] Vector Mask
- [ ] Smart Object
- [ ] Video
- [x] Layer Style
- [ ] Layer
- [ ] All Layers

#### Layer › Arrange

- [ ] Bring to Front
- [ ] Bring Forward
- [ ] Send Backward
- [ ] Send to Back
- [ ] Reverse

#### Layer › Combine Shapes

- [ ] Unite Shapes
- [ ] Subtract Front Shape
- [ ] Unite Shapes at Overlap
- [ ] Subtract Shapes at Overlap

#### Layer › Align

- [ ] Top Edges
- [ ] Vertical Centers
- [ ] Bottom Edges
- [ ] Left Edges
- [ ] Horizontal Centers
- [ ] Right Edges

#### Layer › Distribute

- [ ] Top Edges
- [ ] Vertical Centers
- [ ] Bottom Edges
- [ ] Left Edges
- [ ] Horizontal Centers
- [ ] Right Edges
- [ ] Horizontally
- [ ] Vertically

#### Layer › Matting

- [ ] Color Decontaminate…
- [ ] Defringe…
- [ ] Remove Black Matte
- [ ] Remove White Matte

### Type (0 / 74)


#### Type › Panels

- [ ] Character Panel
- [ ] Paragraph Panel
- [ ] Glyphs Panel
- [ ] Character Styles Panel
- [ ] Paragraph Styles Panel

#### Type › Anti-Alias

- [ ] None
- [ ] Sharp
- [ ] Crisp
- [ ] Strong
- [ ] Smooth
- [ ] Windows LCD
- [ ] Windows

#### Type › Orientation

- [ ] Horizontal
- [ ] Vertical

#### Type › OpenType

- [ ] Standard Ligatures
- [ ] Contextual Alternates
- [ ] Discretionary Ligatures
- [ ] Swash
- [ ] Oldstyle
- [ ] Stylistic Alternates
- [ ] Titling Alternates
- [ ] Ornaments
- [ ] Ordinals
- [ ] Fractions

#### Type › OpenType › Numerals

- [ ] Default
- [ ] Lining
- [ ] Oldstyle
- [ ] Proportional
- [ ] Tabular
- [ ] Proportional Lining
- [ ] Tabular Lining
- [ ] Proportional Oldstyle
- [ ] Tabular Oldstyle

#### Type › OpenType › Stylistic Sets

- [ ] Set 1
- [ ] Set 2
- [ ] Set 3
- [ ] Set 4
- [ ] Set 5
- [ ] Set 6
- [ ] Set 7
- [ ] Set 8
- [ ] Set 9
- [ ] Set 10
- [ ] Set 11
- [ ] Set 12
- [ ] Set 13
- [ ] Set 14
- [ ] Set 15
- [ ] Set 16
- [ ] Set 17
- [ ] Set 18
- [ ] Set 19
- [ ] Set 20
- [ ] Create Work Path
- [ ] Convert to Shape
- [ ] Rasterize Type Layer
- [ ] Convert to Paragraph Text
- [ ] Convert to Point Text
- [ ] Warp Text…
- [ ] Update All Text Layers
- [ ] Replace All Missing Fonts
- [ ] Resolve Missing Fonts…
- [ ] Paste Lorem Ipsum
- [ ] Load Default Type Styles
- [ ] Save Default Type Styles


#### Type › Font Preview Size

- [ ] Small
- [ ] Medium
- [ ] Large
- [ ] Extra Large
- [ ] Huge

#### Type › Language Options

- [ ] Default Features
- [ ] East Asian Features
- [ ] Middle Eastern Features
- [ ] Middle Eastern & South Asian Composer

### Select (8 / 25)

- [x] All
- [x] Deselect
- [ ] Reselect
- [x] Inverse
- [ ] Convert to Shape
- [ ] All Layers
- [ ] Deselect Layers
- [ ] Find Layers
- [ ] Isolate Layers
- [ ] Color Range…
- [ ] Focus Area…
- [ ] Subject
- [ ] Sky
- [ ] Select and Mask…
- [ ] Grow
- [ ] Similar
- [ ] Transform Selection
- [ ] Edit in Quick Mask Mode
- [ ] Load Selection…
- [ ] Save Selection…


#### Select › Modify

- [x] Border…
- [x] Smooth…
- [x] Expand…
- [x] Contract…
- [x] Feather…

### Filter (12 / 75)

- [ ] Last Filter
- [ ] Convert for Smart Filters
- [ ] Filter Gallery…
- [ ] RAW Develop Filter…
- [ ] Adaptive Wide Angle…
- [ ] Lens Correction…
- [ ] Liquify…
- [ ] Vanishing Point…


#### Filter › Blur

- [ ] Average
- [ ] Blur
- [ ] Blur More
- [ ] Box Blur…
- [x] Gaussian Blur…
- [ ] Lens Blur…
- [x] Motion Blur…
- [x] Radial Blur…
- [ ] Shape Blur…
- [ ] Smart Blur…
- [ ] Surface Blur…

#### Filter › Blur Gallery

- [ ] Field Blur…
- [ ] Iris Blur…
- [ ] Tilt-Shift…
- [ ] Path Blur…
- [ ] Spin Blur…

#### Filter › Distort

- [ ] Displace…
- [ ] Pinch…
- [ ] Polar Coordinates…
- [ ] Ripple…
- [ ] Shear…
- [ ] Spherize…
- [x] Twirl…
- [x] Wave…
- [ ] ZigZag…

#### Filter › Noise

- [x] Add Noise…
- [ ] Despeckle
- [ ] Dust & Scratches…
- [x] Median…
- [ ] Reduce Noise…

#### Filter › Pixelate

- [ ] Color Halftone…
- [ ] Crystallize…
- [ ] Facet
- [ ] Fragment
- [ ] Mezzotint…
- [ ] Mosaic…
- [ ] Pointillize…

#### Filter › Render

- [ ] Flame…
- [ ] Picture Frame…
- [ ] Tree…
- [ ] Clouds
- [ ] Difference Clouds
- [ ] Fibers…
- [ ] Lens Flare…
- [ ] Lighting Effects…

#### Filter › Sharpen

- [ ] Sharpen
- [ ] Sharpen Edges
- [ ] Sharpen More
- [ ] Smart Sharpen…
- [x] Unsharp Mask…

#### Filter › Stylize

- [ ] Diffuse…
- [x] Emboss…
- [ ] Extrude…
- [x] Find Edges
- [x] Oil Paint…
- [ ] Solarize
- [ ] Tiles…
- [ ] Trace Contour…
- [ ] Wind…

#### Filter › Video

- [ ] De-Interlace…
- [ ] NTSC Colors

#### Filter › Other

- [ ] Custom…
- [ ] HSB/HSL
- [x] High Pass…
- [ ] Maximum…
- [ ] Minimum…
- [ ] Offset…

### View (7 / 79)


#### View › Proof Setup

- [ ] Custom…
- [ ] Working CMYK
- [ ] Working Cyan Plate
- [ ] Working Magenta Plate
- [ ] Working Yellow Plate
- [ ] Working Black Plate
- [ ] Working CMY Plates
- [ ] Legacy Macintosh RGB (Gamma 1.8)
- [ ] Internet Standard RGB (sRGB)
- [ ] Monitor RGB
- [ ] Color Blindness - Protanopia-type
- [ ] Color Blindness - Deuteranopia-type
- [ ] Proof Colors
- [ ] Gamut Warning
- [ ] Pixel Aspect Ratio Correction
- [ ] 32-bit Preview Options…
- [x] Zoom In
- [x] Zoom Out
- [x] Fit on Screen
- [ ] Fit Layer(s) on Screen
- [ ] Fit Artboard on Screen
- [x] 100%
- [ ] 200%
- [ ] Print Size
- [ ] Actual Size
- [x] Flip Horizontal
- [ ] Extras
- [ ] Rulers
- [ ] Snap
- [ ] Lock Slices
- [ ] Clear Slices
- [ ] Pattern Preview
- [ ] Pixel Art Preview


#### View › Pixel Aspect Ratio

- [ ] Custom Pixel Aspect Ratio…
- [ ] Square
- [ ] D1/DV NTSC (0.91)
- [ ] D1/DV PAL (1.09)
- [ ] D1/DV NTSC Widescreen (1.21)
- [ ] HDV 1080/DVCPRO HD 720 (1.33)
- [ ] D1/DV PAL Widescreen (1.46)
- [ ] DVCPRO HD 1080/HDV 1080 (1.5)
- [ ] Anamorphic 2:1 (2)

#### View › Screen Mode

- [ ] Standard Screen Mode
- [ ] Full Screen Mode With Menu Bar
- [ ] Full Screen Mode

#### View › Show

- [ ] Layer Edges
- [ ] Selection Edges
- [ ] Target Path
- [ ] Grid
- [ ] Guides
- [ ] Canvas Guides
- [ ] Artboard Guides
- [ ] Artboard Names
- [ ] Count
- [ ] Smart Guides
- [ ] Slices
- [ ] Notes
- [ ] Pixel Grid
- [ ] Brush Preview
- [ ] Mesh
- [ ] Edit Pins
- [x] All
- [ ] Show Extras Options…

#### View › Snap To

- [ ] Guides
- [ ] Grid
- [ ] Layers
- [ ] Slices
- [ ] Document Bounds
- [x] All
- [ ] None

#### View › Guides

- [ ] Edit Selected Guides
- [ ] Lock Guides
- [ ] Clear Guides
- [ ] Clear Selected Guides
- [ ] Clear Selected Artboard Guides
- [ ] Clear Canvas Guides
- [ ] New Guide…
- [ ] New Guide Layout…
- [ ] New Guides From Shape

### Window (0 / 63)


#### Window › Arrange

- [ ] Tile All Vertically
- [ ] Tile All Horizontally
- [ ] 2-up Horizontal
- [ ] 2-up Vertical
- [ ] 3-up Horizontal
- [ ] 3-up Vertical
- [ ] 3-up Stacked
- [ ] 4-up
- [ ] 6-up
- [ ] Consolidate All to Tabs
- [ ] Cascade
- [ ] Tile
- [ ] Float in Window
- [ ] Float All in Windows
- [ ] Match Zoom
- [ ] Match Location
- [ ] Match Rotation
- [ ] Match All
- [ ] New Window

#### Window › Workspace

- [ ] Essentials
- [ ] Photography
- [ ] Painting
- [ ] Pixel Art
- [ ] Graphic and Web
- [ ] Motion
- [ ] Reset Workspace
- [ ] New Workspace…
- [ ] Delete Workspace…
- [ ] Keyboard Shortcuts & Menus…
- [ ] Lock Workspace
- [ ] Actions
- [ ] Adjustments
- [ ] Brush Settings
- [ ] Brushes
- [ ] Channels
- [ ] Character
- [ ] Character Styles
- [ ] Clone Source
- [ ] Color
- [ ] Glyphs
- [ ] Gradients
- [ ] Histogram
- [ ] History
- [ ] Info
- [ ] Layer Comps
- [ ] Layers
- [ ] Measurement Log
- [ ] Modifier Keys
- [ ] Navigator
- [ ] Notes
- [ ] Paragraph
- [ ] Paragraph Styles
- [ ] Paths
- [ ] Patterns
- [ ] Properties
- [ ] Shapes
- [ ] Styles
- [ ] Swatches
- [ ] Timeline
- [ ] Tool Presets
- [ ] Options
- [ ] Tools
- [ ] Contextual Task Bar


## Dialoghi di PhotoCraft (famiglie in crates/ui-egui/src/dialogs)

Da riprodurre in AXAML dove manca l'equivalente. Presenti oggi: Nuova immagine, Ridimensiona (completo), Dimensione tela, Regolazioni parametriche, Curve, Trasformazione libera (numerica), Stile livello, Errore.

- [ ] adjust dialog
- [ ] adjust editors
- [ ] adjust preview
- [ ] auto align ui
- [ ] auto blend ui
- [ ] bitmap dialog
- [ ] blend options
- [ ] brush preset dialog
- [ ] caf ui
- [ ] calculations ui
- [ ] camera raw detail ui
- [ ] camera raw scope ui
- [ ] camera raw ui
- [ ] channel options ui
- [ ] color picker preview
- [ ] color picker ui
- [ ] color range ui
- [ ] color settings dialog
- [ ] color table ui
- [ ] conditional mode change dialog
- [ ] contact sheet ui
- [ ] count group name ui
- [ ] dds options ui
- [ ] define pattern dialog
- [ ] discard ui
- [ ] distort ui
- [ ] duplicate layer ui
- [ ] equalize ui
- [ ] export dialog
- [ ] file forms
- [ ] file ui
- [ ] fill script ui
- [ ] fill ui
- [ ] filter dialog
- [ ] filter preview ui
- [ ] find replace ui
- [ ] gallery ui
- [ ] guide layout ui
- [ ] hdr sources dialog
- [ ] history options ui
- [ ] image processor ui
- [ ] jpeg options ui
- [ ] layer from background ui
- [ ] layer style
- [ ] lens batch ui
- [ ] liquify ui
- [ ] merge channels ui
- [ ] new doc ui
- [ ] new group ui
- [ ] new guide ui
- [ ] new layer ui
- [ ] paragraph text size
- [ ] pattern fill ui
- [ ] preset group prompt
- [ ] rasterize prompt
- [ ] raw options ui
- [ ] rename layers ui
- [ ] rotate canvas ui
- [ ] select mask ui
- [ ] shape dialog
- [ ] shape fill ui
- [ ] sizing
- [ ] smart filter dialog
- [ ] snapshot dialog
- [ ] solid fill ui
- [ ] stack dialog
- [ ] stroke ui
- [ ] targa options ui
- [ ] tiff options ui
- [ ] vp ui
- [ ] wide angle ui
