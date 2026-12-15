using Avalonia.Controls;
using Avalonia.Media;
using Stilo.Office.Core;
using Stilo.Office.Images.Engine;

namespace Stilo.Office.App.Views.Images;

/// <summary>Tipo di pagina della finestra Stile livello (cambia quali parametri compaiono).</summary>
public enum EffectKind { Shadow, Glow, Bevel, BevelContour, BevelTexture, Satin, ColorOverlay, GradientOverlay, PatternOverlay, Stroke }

/// <summary>Modello di vista di un effetto di livello: espone i campi del motore alla UI e segnala ogni modifica.</summary>
public sealed class EffectVm : Observable
{
    private readonly StyleEffect _e;
    private readonly LayerStyle _style;
    private readonly Action _changed;
    private string _hex, _hex2;
    private IBrush _swatch, _swatch2;

    public EffectVm(StyleEffect effect, LayerStyle style, EffectKind kind, string title, Action changed, bool inner = false)
    {
        _e = effect; _style = style; _changed = changed; Title = title; Kind = kind; IsInner = inner;
        _hex = Hex6(effect.R, effect.G, effect.B); _hex2 = Hex6(effect.R2, effect.G2, effect.B2);
        _swatch = Br(effect.R, effect.G, effect.B); _swatch2 = Br(effect.R2, effect.G2, effect.B2);
    }

    private static string Hex6(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";
    private static IBrush Br(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
    private static string[] Names(string prefix, params string[] ids) => ids.Select(i => Loc.T(prefix + i)).ToArray();

    public string Title { get; }
    public StyleEffect Effect => _e;
    public EffectKind Kind { get; }
    public bool IsInner { get; }

    // ── Elenchi per i menu a tendina ─────────────────────────────────────────
    public string[] ModeNames { get; } = Enum.GetValues<BlendMode>().Select(m => Loc.T("img.blend." + m)).ToArray();
    public string[] ContourNames { get; } = Names("img.style.contour.", LayerStyle.Contours);
    public string[] PatternNames { get; } = Names("img.style.pattern.", LayerStyle.Patterns);
    public string[] BevelStyleNames { get; } = Names("img.style.bevel.", "outer", "inner", "emboss", "pillow", "strokeemboss");
    public string[] TechniqueNames { get; } = Names("img.style.tech.", "smooth", "chiselhard", "chiselsoft");
    public string[] DirectionNames { get; } = Names("img.style.dir.", "up", "down");
    public string[] GradStyleNames { get; } = Names("img.style.grad.", "linear", "radial", "angle", "reflected", "diamond");
    public string[] SourceNames { get; } = Names("img.style.source.", "edge", "center");
    public string[] PositionNames { get; } = [Loc.T("img.style.out"), Loc.T("img.style.in"), Loc.T("img.style.center")];

    // ── Quali righe mostrare ─────────────────────────────────────────────────
    public bool ShowGeneric => ShowMode && Kind != EffectKind.Bevel;
    public bool ShowScale => Kind is EffectKind.GradientOverlay or EffectKind.PatternOverlay;
    public bool ShowSizeGeneric => Kind is EffectKind.Shadow or EffectKind.Glow or EffectKind.Satin or EffectKind.Stroke;
    public bool ShowMode => Kind is not (EffectKind.BevelContour or EffectKind.BevelTexture);
    public bool ShowColor => Kind is EffectKind.Shadow or EffectKind.Glow or EffectKind.Satin or EffectKind.ColorOverlay or EffectKind.GradientOverlay or EffectKind.PatternOverlay or EffectKind.Stroke;
    public bool ShowColor2 => Kind is EffectKind.GradientOverlay or EffectKind.PatternOverlay || (Kind == EffectKind.Glow && _e.UseGradient);
    public bool ShowGlowGradient => Kind == EffectKind.Glow;
    public bool ShowOpacity => ShowMode;
    public bool ShowAngle => Kind is EffectKind.Shadow or EffectKind.Satin or EffectKind.Bevel or EffectKind.GradientOverlay;
    public bool ShowGlobalLight => Kind is EffectKind.Shadow or EffectKind.Bevel;
    public bool ShowAltitude => Kind == EffectKind.Bevel;
    public bool ShowDistance => Kind is EffectKind.Shadow or EffectKind.Satin;
    public bool ShowSpread => Kind is EffectKind.Shadow or EffectKind.Glow;
    public bool ShowSize => Kind is EffectKind.Shadow or EffectKind.Glow or EffectKind.Bevel or EffectKind.Satin or EffectKind.Stroke;
    public bool ShowPosition => Kind == EffectKind.Stroke;
    public bool ShowQuality => Kind is EffectKind.Shadow or EffectKind.Glow or EffectKind.Satin;
    public bool ShowRange => Kind == EffectKind.Glow;
    public bool ShowSource => Kind == EffectKind.Glow && IsInner;
    public bool ShowInvert => Kind == EffectKind.Satin;
    public bool ShowBevelStructure => Kind == EffectKind.Bevel;
    public bool ShowBevelShading => Kind == EffectKind.Bevel;
    public bool ShowGradient => Kind == EffectKind.GradientOverlay;
    public bool ShowPattern => Kind == EffectKind.PatternOverlay;
    public bool ShowContourPage => Kind == EffectKind.BevelContour;
    public bool ShowTexturePage => Kind == EffectKind.BevelTexture;
    public bool ShowStructureHeader => Kind is not (EffectKind.BevelContour or EffectKind.BevelTexture);

    // ── Valori ───────────────────────────────────────────────────────────────
    public IBrush Swatch { get => _swatch; private set => Set(ref _swatch, value); }
    public IBrush Swatch2 { get => _swatch2; private set => Set(ref _swatch2, value); }

    public bool Enabled
    {
        get => Kind switch { EffectKind.BevelContour => _e.UseContour, EffectKind.BevelTexture => _e.UseTexture, _ => _e.Enabled };
        set
        {
            switch (Kind) { case EffectKind.BevelContour: _e.UseContour = value; break; case EffectKind.BevelTexture: _e.UseTexture = value; break; default: _e.Enabled = value; break; }
            Raise(); _changed();
        }
    }
    public int ModeIndex { get => (int)_e.Mode; set { _e.Mode = (BlendMode)Math.Max(0, value); Raise(); _changed(); } }
    public int Mode2Index { get => (int)_e.Mode2; set { _e.Mode2 = (BlendMode)Math.Max(0, value); Raise(); _changed(); } }
    public double OpacityPct { get => _e.Opacity * 100; set { _e.Opacity = Math.Round(value) / 100; Raise(); _changed(); } }
    public double Opacity2Pct { get => _e.Opacity2 * 100; set { _e.Opacity2 = Math.Round(value) / 100; Raise(); _changed(); } }
    public double Angle
    {
        get => _e.UseGlobalLight ? _style.GlobalAngle : _e.Angle;
        set { var v = Math.Round(value); if (_e.UseGlobalLight) _style.GlobalAngle = v; else _e.Angle = v; Raise(); _changed(); }
    }
    public bool UseGlobalLight { get => _e.UseGlobalLight; set { _e.UseGlobalLight = value; Raise(); Raise(nameof(Angle)); Raise(nameof(Altitude)); _changed(); } }
    public double Altitude
    {
        get => _e.UseGlobalLight ? _style.GlobalAltitude : _e.Altitude;
        set { var v = Math.Round(value); if (_e.UseGlobalLight) _style.GlobalAltitude = v; else _e.Altitude = v; Raise(); _changed(); }
    }
    public double Distance { get => _e.Distance; set { _e.Distance = Math.Round(value); Raise(); _changed(); } }
    public double Size { get => _e.Size; set { _e.Size = Math.Round(value); Raise(); _changed(); } }
    public double Spread { get => _e.Spread; set { _e.Spread = Math.Round(value); Raise(); _changed(); } }
    public int PositionIndex { get => _e.Position; set { _e.Position = Math.Max(0, value); Raise(); _changed(); } }
    public double Noise { get => _e.Noise; set { _e.Noise = Math.Round(value); Raise(); _changed(); } }
    public int ContourIndex { get => _e.Contour; set { _e.Contour = Math.Max(0, value); Raise(); _changed(); } }
    public double Range { get => _e.Range; set { _e.Range = Math.Round(value); Raise(); _changed(); } }
    public bool UseGradient { get => _e.UseGradient; set { _e.UseGradient = value; Raise(); Raise(nameof(ShowColor2)); _changed(); } }
    public int SourceIndex { get => _e.Source; set { _e.Source = Math.Max(0, value); Raise(); _changed(); } }
    public bool Invert { get => _e.Invert; set { _e.Invert = value; Raise(); _changed(); } }
    public int GradStyleIndex { get => _e.GradStyle; set { _e.GradStyle = Math.Max(0, value); Raise(); _changed(); } }
    public double Scale { get => _e.Scale; set { _e.Scale = Math.Round(value); Raise(); _changed(); } }
    public bool Reverse { get => _e.Reverse; set { _e.Reverse = value; Raise(); _changed(); } }
    public int PatternIndex { get => _e.Pattern; set { _e.Pattern = Math.Max(0, value); Raise(); _changed(); } }
    public int BevelStyleIndex { get => (int)_e.BevelStyle; set { _e.BevelStyle = (BevelStyle)Math.Max(0, value); Raise(); _changed(); } }
    public int TechniqueIndex { get => _e.Technique; set { _e.Technique = Math.Max(0, value); Raise(); _changed(); } }
    public double Depth { get => _e.Depth; set { _e.Depth = Math.Round(value); Raise(); _changed(); } }
    public int DirectionIndex { get => _e.Direction; set { _e.Direction = Math.Max(0, value); Raise(); _changed(); } }
    public double Soften { get => _e.Soften; set { _e.Soften = Math.Round(value); Raise(); _changed(); } }
    public int GlossContourIndex { get => _e.GlossContour; set { _e.GlossContour = Math.Max(0, value); Raise(); _changed(); } }
    public int TexturePatternIndex { get => _e.TexturePattern; set { _e.TexturePattern = Math.Max(0, value); Raise(); _changed(); } }
    public double TextureScale { get => _e.TextureScale; set { _e.TextureScale = Math.Round(value); Raise(); _changed(); } }
    public double TextureDepth { get => _e.TextureDepth; set { _e.TextureDepth = Math.Round(value); Raise(); _changed(); } }

    public string Hex
    {
        get => _hex;
        set
        {
            if (!Set(ref _hex, value) || !Color.TryParse(value, out var c)) return;
            _e.R = c.R; _e.G = c.G; _e.B = c.B; Swatch = new SolidColorBrush(c); _changed();
        }
    }

    public string Hex2
    {
        get => _hex2;
        set
        {
            if (!Set(ref _hex2, value) || !Color.TryParse(value, out var c)) return;
            _e.R2 = c.R; _e.G2 = c.G; _e.B2 = c.B; Swatch2 = new SolidColorBrush(c); _changed();
        }
    }
}

/// <summary>Voce dell'elenco a sinistra: «Opzioni di fusione» (senza casella), un effetto o una sotto-voce, con la sua casella.</summary>
public sealed class StyleItemVm : Observable
{
    public StyleItemVm(string title, EffectVm? effect, bool sub = false)
    {
        Title = title; Effect = effect; IsSub = sub;
        if (effect is not null) effect.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(EffectVm.Enabled)) Raise(nameof(Enabled)); };
    }
    public string Title { get; }
    public EffectVm? Effect { get; }
    public bool IsSub { get; }
    public Avalonia.Thickness Indent => new(IsSub ? 18 : 0, 0, 0, 0);
    public bool HasCheck => Effect is not null;
    public bool Enabled { get => Effect?.Enabled ?? false; set { if (Effect is not null) Effect.Enabled = value; } }
}

/// <summary>Pagina di un effetto nel dialogo «Stile livello». Il <see cref="EffectVm"/> arriva dal DataContext.</summary>
public sealed partial class EffectSection : UserControl
{
    public EffectSection() => InitializeComponent();
}
