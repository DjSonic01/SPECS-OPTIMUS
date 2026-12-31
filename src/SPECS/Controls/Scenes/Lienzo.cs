using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// El contexto 2D del navegador sobre un <see cref="DrawingContext"/>, con los mismos nombres para portar las
/// escenas casi línea por línea. Uso: <c>using (lienzo.Begin(dc)) { ... }</c>. Solo desde el hilo de la interfaz.
/// </summary>
internal sealed class Lienzo : IDisposable
{
    private struct State
    {
        public Matrix M;
        public Estilo Fill, Stroke;
        public double Alpha, Width, Miter, DashOffset;
        public PenLineCap Cap;
        public PenLineJoin Join;
        public double[]? Dash;
        public string Font, Align, Baseline;
        public int Clips;
    }

    private State _s;
    private readonly Stack<State> _saved = new();
    private DrawingContext _dc = null!;
    private readonly Trazado _path = new();
    private readonly Trazado _scratch = new();
    private Matrix _pathM = Matrix.Identity;   // matriz en la que están guardados los puntos del trazado actual
    private Matrix _xf = Matrix.Identity;      // transformación apilada ahora en el DrawingContext
    private bool _xfPushed;
    private int _clips;

    private static readonly Dictionary<uint, SolidColorBrush> Solids = new();
    private static readonly Dictionary<PenKey, Pen> Pens = new();

    // ---------- ciclo ----------

    /// <summary>Empieza a pintar en <paramref name="dc"/> con el estado inicial del canvas.</summary>
    public Lienzo Begin(DrawingContext dc)
    {
        _dc = dc;
        _saved.Clear();
        _path.Clear();
        _xfPushed = false; _clips = 0;
        _s = new State
        {
            M = Matrix.Identity, Fill = Colors.Black, Stroke = Colors.Black, Alpha = 1, Width = 1, Miter = 10,
            Cap = PenLineCap.Flat, Join = PenLineJoin.Miter, Font = "10px sans-serif", Align = "start", Baseline = "alphabetic",
        };
        return this;
    }

    /// <summary>Deshace transformaciones y recortes que hayan quedado apilados.</summary>
    public void End()
    {
        UnpushXf();
        for (; _clips > 0; _clips--) _dc.Pop();
    }

    void IDisposable.Dispose() => End();

    // ---------- estado ----------

    public Estilo fillStyle { get => _s.Fill; set { if (value.Valid) _s.Fill = value; } }
    public Estilo strokeStyle { get => _s.Stroke; set { if (value.Valid) _s.Stroke = value; } }
    /// <summary>Como el canvas, ignora valores fuera de 0..1.</summary>
    public double globalAlpha { get => _s.Alpha; set { if (value >= 0 && value <= 1) _s.Alpha = value; } }
    public double lineWidth { get => _s.Width; set { if (value > 0 && double.IsFinite(value)) _s.Width = value; } }
    public double miterLimit { get => _s.Miter; set { if (value > 0 && double.IsFinite(value)) _s.Miter = value; } }
    public string lineCap { set => _s.Cap = value switch { "round" => PenLineCap.Round, "square" => PenLineCap.Square, _ => PenLineCap.Flat }; }
    public string lineJoin { set => _s.Join = value switch { "round" => PenLineJoin.Round, "bevel" => PenLineJoin.Bevel, _ => PenLineJoin.Miter }; }
    public double lineDashOffset { get => _s.DashOffset; set => _s.DashOffset = value; }
    public void setLineDash(params double[] segments) => _s.Dash = segments.Length == 0 ? null : (double[])segments.Clone();
    public string font { get => _s.Font; set => _s.Font = value; }
    public string textAlign { get => _s.Align; set => _s.Align = value; }
    public string textBaseline { get => _s.Baseline; set => _s.Baseline = value; }

    public void save()
    {
        _s.Clips = _clips;
        _saved.Push(_s);
    }

    public void restore()
    {
        if (!_saved.TryPop(out var s)) return;
        _s = s;
        if (_clips > s.Clips)
        {
            UnpushXf();
            for (; _clips > s.Clips; _clips--) _dc.Pop();
        }
    }

    // ---------- transformaciones ----------

    public void translate(double x, double y) => _s.M.TranslatePrepend(x, y);
    public void scale(double x, double y) => _s.M.ScalePrepend(x, y);
    public void rotate(double radians) => _s.M.RotatePrepend(radians * 180 / Math.PI);
    public void transform(double a, double b, double c, double d, double e, double f) => _s.M.Prepend(new Matrix(a, b, c, d, e, f));

    private void UnpushXf()
    {
        if (!_xfPushed) return;
        _dc.Pop();
        _xfPushed = false;
    }

    private void SetXf(in Matrix m)
    {
        if (_xfPushed && _xf == m) return;
        UnpushXf();
        if (m.IsIdentity) return;
        var t = new MatrixTransform(m);
        t.Freeze();
        _dc.PushTransform(t);
        _xf = m; _xfPushed = true;
    }

    // ---------- trazado ----------

    /// <summary>El canvas transforma cada punto con la matriz vigente al agregarlo.</summary>
    private Trazado Path()
    {
        if (_path.IsEmpty)
        {
            _pathM = _s.M.HasInverse ? _s.M : Matrix.Identity;
        }
        if (_s.M == _pathM) _path.Pre = null;
        else
        {
            var inv = _pathM; inv.Invert();
            _path.Pre = Matrix.Multiply(_s.M, inv);
        }
        return _path;
    }

    public void beginPath() => _path.Clear();
    public void moveTo(double x, double y) => Path().moveTo(x, y);
    public void lineTo(double x, double y) => Path().lineTo(x, y);
    public void quadraticCurveTo(double cx, double cy, double x, double y) => Path().quadraticCurveTo(cx, cy, x, y);
    public void bezierCurveTo(double c1x, double c1y, double c2x, double c2y, double x, double y) => Path().bezierCurveTo(c1x, c1y, c2x, c2y, x, y);
    public void arc(double x, double y, double r, double start, double end, bool ccw = false) => Path().arc(x, y, r, start, end, ccw);
    public void ellipse(double x, double y, double rx, double ry, double rotation, double start, double end, bool ccw = false)
        => Path().ellipse(x, y, rx, ry, rotation, start, end, ccw);
    public void rect(double x, double y, double w, double h) => Path().rect(x, y, w, h);
    public void closePath() => _path.closePath();

    // ---------- pintar ----------

    private byte Alpha(byte a) => (byte)(a * _s.Alpha + .5);

    private static SolidColorBrush Solid(uint argb)
    {
        if (Solids.TryGetValue(argb, out var b)) return b;
        if (Solids.Count > 8000) Solids.Clear();
        b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
        b.Freeze();
        return Solids[argb] = b;
    }

    private static uint Argb(Color c, byte alpha) => (uint)(alpha << 24 | c.R << 16 | c.G << 8 | c.B);

    /// <summary>Pincel para el estilo actual, o null si no se vería nada.</summary>
    private Brush? FillBrush()
    {
        var f = _s.Fill;
        if (f.Grad is { } g)
        {
            byte ga = Alpha(255);
            return ga == 0 ? null : g.Brush(ga);
        }
        byte a = Alpha(f.Color.A);
        return a == 0 ? null : Solid(Argb(f.Color, a));
    }

    private Pen? StrokePen()
    {
        var st = _s.Stroke;
        byte a = Alpha(st.Grad is null ? st.Color.A : (byte)255);
        if (a == 0) return null;
        var key = new PenKey(st.Grad is null ? Argb(st.Color, a) : 0, _s.Width, _s.Cap, _s.Join, _s.Miter);
        if (_s.Dash is { } d)
        {
            // WPF mide los guiones en grosores de lápiz
            var dashes = new DoubleCollection();
            for (int i = 0; i < (d.Length % 2 == 0 ? d.Length : d.Length * 2); i++) dashes.Add(d[i % d.Length] / _s.Width);
            return key.Make(st.Grad?.Brush(a) ?? Solid(key.Argb), new DashStyle(dashes, _s.DashOffset / _s.Width));
        }
        if (st.Grad is { } g) return g.Pen(a, key);
        if (Pens.TryGetValue(key, out var p)) return p;
        if (Pens.Count > 4000) Pens.Clear();
        return Pens[key] = key.Make(Solid(key.Argb));
    }

    /// <summary>Color liso y matriz sin rotación: se puede pintar ya transformado, sin apilar nada.</summary>
    private bool Flat => _s.Fill.Grad is null && _s.M.M12 == 0 && _s.M.M21 == 0 && !(_xfPushed && _xf == _s.M);

    private void FillShape(Trazado.Shape shape, Rect r, Brush b)
    {
        if (Flat)
        {
            SetXf(Matrix.Identity);
            r = new Rect(_s.M.Transform(r.TopLeft), _s.M.Transform(r.BottomRight));
        }
        else SetXf(_s.M);
        if (shape == Trazado.Shape.Rect) _dc.DrawRectangle(b, null, r);
        else _dc.DrawEllipse(b, null, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2);
    }

    /// <summary>La geometría del trazado actual, llevada a las coordenadas vigentes.</summary>
    private Geometry CurrentGeometry()
    {
        if (_s.M == _pathM) return _path.Geometry;
        var inv = _s.M; inv.Invert();
        return Moved(_path.Geometry, Matrix.Multiply(_pathM, inv));
    }

    private static Geometry Moved(Geometry g, Matrix m)
    {
        var group = new GeometryGroup { FillRule = FillRule.Nonzero, Transform = new MatrixTransform(m) };
        group.Children.Add(g);
        group.Freeze();
        return group;
    }

    public void fill()
    {
        if (_path.IsEmpty || !_s.M.HasInverse || FillBrush() is not { } b) return;
        if (_path.Simple != Trazado.Shape.None && _s.M == _pathM) { FillShape(_path.Simple, _path.SimpleBounds, b); return; }
        var geo = CurrentGeometry();
        SetXf(_s.M);
        _dc.DrawGeometry(b, null, geo);
    }

    public void stroke()
    {
        if (_path.IsEmpty || !_s.M.HasInverse || StrokePen() is not { } p) return;
        var geo = CurrentGeometry();
        SetXf(_s.M);
        _dc.DrawGeometry(null, p, geo);
    }

    public void clip() => Clip(_path.IsEmpty ? Geometry.Empty : _pathM.IsIdentity ? _path.Geometry : Moved(_path.Geometry, _pathM));

    public void fill(Trazado path)
    {
        if (!_s.M.HasInverse || FillBrush() is not { } b) return;
        SetXf(_s.M);
        _dc.DrawGeometry(b, null, path.Geometry);
    }

    public void stroke(Trazado path)
    {
        if (!_s.M.HasInverse || StrokePen() is not { } p) return;
        SetXf(_s.M);
        _dc.DrawGeometry(null, p, path.Geometry);
    }

    public void clip(Trazado path) => Clip(_s.M.IsIdentity ? path.Geometry : Moved(path.Geometry, _s.M));

    private void Clip(Geometry g)
    {
        UnpushXf();
        _dc.PushClip(g);
        _clips++;
    }

    public void fillRect(double x, double y, double w, double h)
    {
        if (w == 0 || h == 0 || !double.IsFinite(x + y + w + h) || FillBrush() is not { } b) return;
        FillShape(Trazado.Shape.Rect, new Rect(new Point(x, y), new Point(x + w, y + h)), b);
    }

    /// <summary>Una línea suelta, sin armar geometría. En este rasterizador, muchas sueltas cuestan menos que un
    /// trazado largo: paga por el área que abarca cada figura.</summary>
    public void strokeLine(double x0, double y0, double x1, double y1)
    {
        if (!_s.M.HasInverse || StrokePen() is not { } p) return;
        SetXf(_s.M);
        _dc.DrawLine(p, new Point(x0, y0), new Point(x1, y1));
    }

    public void strokeRect(double x, double y, double w, double h)
    {
        if (!_s.M.HasInverse || StrokePen() is not { } p) return;
        _scratch.Clear();
        _scratch.rect(x, y, w, h);
        SetXf(_s.M);
        _dc.DrawGeometry(null, p, _scratch.Geometry);
    }

    // ---------- imágenes ----------

    /// <summary>Píxeles reales por unidad: el píxel art lo usa para ampliar con factor entero.</summary>
    public double Dpi { get; set; } = 1;

    /// <summary>Dibuja una imagen sin suavizarla (píxel art).</summary>
    public void drawImage(ImageSource image, double x, double y, double w, double h, double alpha = 1)
    {
        var group = new DrawingGroup { Opacity = alpha };
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.NearestNeighbor);
        group.Children.Add(new ImageDrawing(image, new Rect(x, y, w, h)));
        SetXf(_s.M);
        _dc.DrawDrawing(group);
    }

    // ---------- degradados ----------

    public Degradado createLinearGradient(double x0, double y0, double x1, double y1) => new(x0, y0, x1, y1);
    public Degradado createRadialGradient(double x0, double y0, double r0, double x1, double y1, double r1) => new(x0, y0, r0, x1, y1, r1);

    /// <summary>rgba() sin armar cadenas (para colores que cambian en cada cuadro).</summary>
    public static Color Rgba(double r, double g, double b, double a = 1)
    {
        static byte B(double v) => (byte)Math.Clamp(v + .5, 0, 255);
        return Color.FromArgb(B(a * 255), B(r), B(g), B(b));
    }

    // ---------- texto ----------

    /// <summary>Contorno del texto con el origen en el borde izquierdo de la línea de base.</summary>
    private sealed record Glyphs(Geometry Geometry, double Width, double Size, double Ascent);
    private static readonly Dictionary<(string Font, string Text), Glyphs> Texts = new();
    private static readonly Dictionary<string, (Typeface Face, double Size, double Ascent)> Fonts = new();
    private static readonly Uri FontBase = new("pack://application:,,,/");
    private static readonly Regex FontSize = new(@"(\d+(?:\.\d+)?|\.\d+)px\s+(.+)$", RegexOptions.Compiled);

    private static (Typeface Face, double Size, double Ascent) Font(string css)
    {
        if (Fonts.TryGetValue(css, out var f)) return f;
        var m = FontSize.Match(css);
        double size = m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 10;
        var head = m.Success ? css[..m.Index] : "";
        var names = (m.Success ? m.Groups[2].Value : "sans-serif").Split(',').Select(n => n.Trim().Trim('\'', '"')).Select(n => n switch
        {
            "sans-serif" => "Segoe UI, Arial",
            "serif" => "Times New Roman",
            "monospace" => "Consolas",
            _ => Core.FontCatalog.IsKnown(n) ? Core.FontCatalog.Get(n).Source : n,   // las incluidas, como ThemeService
        });
        var face = new Typeface(new FontFamily(FontBase, string.Join(", ", names)),
            head.Contains("italic") ? FontStyles.Italic : FontStyles.Normal,
            Regex.IsMatch(head, @"\b(bold|[6-9]00)\b") ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
        // parte del cuadro em que queda sobre la línea de base (para textBaseline)
        double ascent = face.TryGetGlyphTypeface(out var g) && g.Height > 0 ? g.Baseline / g.Height : .8;
        if (Fonts.Count > 500) Fonts.Clear();
        return Fonts[css] = (face, size, ascent);
    }

    private Glyphs Text(string text)
    {
        if (Texts.TryGetValue((_s.Font, text), out var g)) return g;
        var (face, size, ascent) = Font(_s.Font);
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, Math.Max(.1, size), Brushes.Black, 1.0);
        var geo = ft.BuildGeometry(new Point(0, -ft.Baseline)) ?? Geometry.Empty;
        if (geo.CanFreeze) geo.Freeze();
        if (Texts.Count > 500) Texts.Clear();
        return Texts[(_s.Font, text)] = new Glyphs(geo, ft.WidthIncludingTrailingWhitespace, size, ascent);
    }

    public double measureText(string text) => Text(text).Width;

    public void fillText(string text, double x, double y, double maxWidth = double.PositiveInfinity)
    {
        if (FillBrush() is { } b) PaintText(text, x, y, maxWidth, b, null);
    }

    public void strokeText(string text, double x, double y, double maxWidth = double.PositiveInfinity)
    {
        if (StrokePen() is { } p) PaintText(text, x, y, maxWidth, null, p);
    }

    private sealed record Run(GlyphTypeface Face, ushort[] Indices, double[] Advances, double Size);
    private static readonly Dictionary<(string Font, string Text), Run?> Runs = new();

    /// <summary>
    /// Como <see cref="fillText"/> pero con los glifos de la fuente en vez de su contorno: cuesta mucho menos, para
    /// las escenas que escriben muchos renglones por cuadro. Siempre alineado a la izquierda y por la línea de base
    /// («alphabetic») o el centro («middle»), sin degradados.
    /// </summary>
    public void fillGlyphs(string text, double x, double y)
    {
        if (text.Length == 0 || !_s.M.HasInverse || FillBrush() is not { } b) return;
        if (!Runs.TryGetValue((_s.Font, text), out var run))
        {
            if (Runs.Count > 1000) Runs.Clear();
            Runs[(_s.Font, text)] = run = MakeRun(_s.Font, text);
        }
        if (run is null) { fillText(text, x, y); return; }   // algún carácter que la fuente no tiene
        if (_s.Baseline == "middle") y += run.Size * (Font(_s.Font).Ascent - .5);
        SetXf(_s.M);
        _dc.DrawGlyphRun(b, new GlyphRun(run.Face, 0, false, run.Size, 1f, run.Indices, new Point(x, y), run.Advances,
            null, null, null, null, null, null));
    }

    private static Run? MakeRun(string font, string text)
    {
        var (face, size, _) = Font(font);
        if (!face.TryGetGlyphTypeface(out var glyphs)) return null;
        var indices = new ushort[text.Length];
        var advances = new double[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            if (!glyphs.CharacterToGlyphMap.TryGetValue(text[i], out indices[i])) return null;
            advances[i] = glyphs.AdvanceWidths[indices[i]] * size;
        }
        return new Run(glyphs, indices, advances, Math.Max(.1, size));
    }

    private void PaintText(string text, double x, double y, double maxWidth, Brush? b, Pen? p)
    {
        if (!_s.M.HasInverse || maxWidth <= 0) return;
        var g = Text(text);
        double sx = g.Width > maxWidth ? maxWidth / g.Width : 1, width = g.Width * sx;
        x -= _s.Align switch { "center" => width / 2, "right" or "end" => width, _ => 0 };
        y += _s.Baseline switch
        {
            "middle" => g.Size * (g.Ascent - .5),
            "top" => g.Size * g.Ascent,
            "hanging" => g.Size * g.Ascent * .8,
            "bottom" or "ideographic" => -g.Size * (1 - g.Ascent),
            _ => 0,
        };
        var local = new Matrix(sx, 0, 0, 1, x, y);
        // con degradado, las coordenadas del pincel tienen que seguir siendo las del lienzo
        if ((b is not null ? _s.Fill.Grad : _s.Stroke.Grad) is not null)
        {
            SetXf(_s.M);
            _dc.DrawGeometry(b, p, Moved(g.Geometry, local));
        }
        else
        {
            SetXf(Matrix.Multiply(local, _s.M));
            _dc.DrawGeometry(b, p, g.Geometry);
        }
    }
}
