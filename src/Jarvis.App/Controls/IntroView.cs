using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Jarvis.App.Shell;
using Jarvis.Core.Intro;

namespace Jarvis.App.Controls;

/// <summary>
/// Zeichnet das Intro zu einem Zeitpunkt der Zeitleiste. Alle Formen entstehen einmal; je Frame ändern sich nur
/// Transformationen, Deckkraft, Strichversatz und beim Einschreiben Texte, damit das Intro auf dem Konsolen-PC flüssig bleibt.
/// </summary>
public sealed class IntroView : Canvas
{
    public const double CenterX = MainWindow.StageWidth / 2;
    /// <summary>Etwas über der Mitte, damit Begrüßung und Datum unter dem Schriftzug Platz haben.</summary>
    public const double CenterY = 520;
    private const double FullTurnDegrees = 360;

    private const double CountInRadius = 150;
    private const double TickInnerRadius = 138;
    private const double TickOuterRadius = 162;
    private const double TickThickness = 5;
    private const double UnlitTickOpacity = 0.22;
    private const double CountInTrackThickness = 1.5;
    private const double CountInTrackOpacity = 0.25;
    /// <summary>Der erste Strich steht oben wie die Zwölf einer Uhr.</summary>
    private const double FirstTickDegrees = -90;

    private const double CoreRadius = 34;
    private const double CoreRingRadius = 46;
    private const double CoreRingThickness = 2;
    /// <summary>So weit wächst der Kernring im Blitz, bevor er sich wieder setzt.</summary>
    private const double CoreBloom = 0.35;
    /// <summary>Der Kern liegt hinter dem Schriftzug und tritt zurück, sobald dieser erscheint.</summary>
    private const double CoreDimAtName = 0.85;
    private const double CoreWhiteShare = 0.55;
    private const double HaloRadius = 180;
    private const double HaloMinScale = 0.5;

    /// <summary>Groß genug, um von der Mitte aus jede Ecke der Bühne zu erreichen.</summary>
    private const double FlashRadius = 1200;
    private const double FlashMinScale = 0.25;
    private const double FlashCoreShare = 0.15;
    private const double FlashFalloffShare = 0.5;
    private const byte FlashCoreAlpha = 0xB3;
    private const byte FlashFalloffAlpha = 0x33;

    public const double GridSpacing = 80;
    private const double GridThickness = 1;
    private const byte GridCenterAlpha = 0x4D;
    private const byte GridEdgeAlpha = 0x0D;

    /// <summary>Die Ringe treten hinter den Schriftzug zurück, ohne zu verschwinden.</summary>
    private const double RingsDimAtName = 0.55;
    private const double ExitScale = 0.12;
    /// <summary>Mitte des Uhrrings ganz rechts in der oberen Leiste; dorthin ziehen sich die Ringe beim Übergang zusammen.</summary>
    private const double ClockX = MainWindow.StageWidth - MainWindow.StageMargin - ClockRing.Diameter / 2;
    private const double ClockY = 64;
    /// <summary>Texte und Raster sind nach diesem Anteil des Übergangs weg, damit nur die Ringe zur Uhr fliegen.</summary>
    private const double ContentFadeShare = 0.5;
    /// <summary>Die Ringe verblassen erst am Ende des Flugs, sonst käme an der Uhr nichts an.</summary>
    private const double RingsFadeStart = 0.6;

    private const double SystemsLeft = MainWindow.StageMargin;
    private const double SystemsTop = 372;
    private const double RowSpacing = 64;
    private const double DotSize = 10;
    private const double DotTop = 15;
    private const double LabelLeft = 24;
    /// <summary>Gleicht die kleinere Schrift der Labels an die Grundlinie der Werte an.</summary>
    private const double LabelTop = 7;
    private const double ValueLeft = 230;
    private const double ValueFontSize = 28;

    private const string Wordmark = "JARVIS";
    private const double LetterSpacing = 24;
    private const double ScanOverhang = 36;
    private const double ScanCoreWidth = 3;
    private const double ScanGlowWidth = 48;
    private const byte ScanGlowAlpha = 0x66;
    /// <summary>Dunkler Grund hinter Schriftzug und Begrüßung, damit die Ringe darunter das Lesen aus drei Metern nicht stören.</summary>
    private const double ScrimWidth = 900;
    private const double ScrimHeight = 360;
    private const double ScrimCenterY = 590;
    private const byte ScrimAlpha = 0xD9;

    private const double GreetingTop = 604;
    private const double GreetingFontSize = 40;
    private const double DateTop = 664;

    /// <summary>Bogen und Lücke im Wechsel, in Grad; zusammen ergeben sie genau einen Vollkreis.</summary>
    private sealed record RingStyle(double Radius, double Thickness, double TurnFactor, bool IsFaint, double[] ArcsAndGaps);

    private sealed record DrawnRing(Ellipse Shape, RotateTransform Turn, double DrawLength, double TurnFactor);

    /// <summary>Jeder Ring dreht anders schnell und in anderer Richtung, so wirkt das Ganze räumlich statt wie ein Rad.</summary>
    private static readonly RingStyle[] RingStyles =
    [
        new(Radius: 110, Thickness: 10, TurnFactor: 1, IsFaint: true, ArcsAndGaps: RepeatArc(count: 72, arc: 1.2, gap: 3.8)),
        new(Radius: 180, Thickness: 3, TurnFactor: -0.6, IsFaint: false, ArcsAndGaps: RepeatArc(count: 3, arc: 100, gap: 20)),
        new(Radius: 260, Thickness: 1.5, TurnFactor: 0.35, IsFaint: true, ArcsAndGaps: RepeatArc(count: 8, arc: 40, gap: 5)),
        new(Radius: 340, Thickness: 6, TurnFactor: -0.2, IsFaint: false, ArcsAndGaps: [14, 76, 6, 94, 14, 76, 6, 74]),
    ];

    private readonly bool _isMotionReduced;
    private readonly Color _cyanColor;
    private readonly SolidColorBrush _cyan;
    private readonly Rectangle _backdrop = new() { Width = MainWindow.StageWidth, Height = MainWindow.StageHeight };
    private readonly Canvas _grid = new();
    private readonly ScaleTransform _horizontalLinesScale = new(0, 1, CenterX, 0);
    private readonly ScaleTransform _verticalLinesScale = new(1, 0, 0, CenterY);
    private readonly Canvas _hud = new();
    private readonly ScaleTransform _hudScale = new(1, 1, CenterX, CenterY);
    private readonly TranslateTransform _hudShift = new();
    private readonly List<Line> _ticks = [];
    private readonly Ellipse _halo = CreateCircle(HaloRadius, 0);
    private readonly ScaleTransform _haloScale = new();
    private readonly Ellipse _core = CreateCircle(CoreRadius, 0);
    private readonly Ellipse _coreRing = CreateCircle(CoreRingRadius, CoreRingThickness);
    private readonly ScaleTransform _coreRingScale = new();
    private readonly List<DrawnRing> _rings = [];
    private readonly Ellipse _flash = CreateCircle(FlashRadius, 0);
    private readonly ScaleTransform _flashScale = new();
    private readonly Canvas _systems = new();
    private readonly List<StatusRow> _rows = [];
    private readonly Rectangle _scrim = new() { Width = ScrimWidth, Height = ScrimHeight };
    private readonly Canvas _name = new();
    private readonly List<(TextBlock Letter, double Left, double Width)> _letters = [];
    private readonly double _nameLeft;
    private readonly double _nameWidth;
    private readonly Canvas _scan = new();
    private readonly TranslateTransform _scanShift = new();
    private readonly TextBlock _greeting;
    private readonly TextBlock _date;
    private int _statusChars;

    /// <param name="isMotionReduced">Bei „Bewegung reduzieren“ fliegen die Ringe nicht zur Uhr, sie verblassen mit dem Grund.</param>
    public IntroView(bool isMotionReduced)
    {
        _isMotionReduced = isMotionReduced;
        Width = MainWindow.StageWidth;
        Height = MainWindow.StageHeight;
        ClipToBounds = true;
        IsHitTestVisible = false;
        _cyanColor = (Color)Application.Current.FindResource("HudCyanColor");
        _cyan = new SolidColorBrush(_cyanColor);
        _cyan.Freeze();

        _backdrop.SetResourceReference(Shape.FillProperty, "InkBrush");
        Children.Add(_backdrop);
        BuildGrid();
        Children.Add(_grid);

        BuildHud();
        Children.Add(_hud);
        _flash.Fill = CreateFlashFill();
        _flash.RenderTransform = _flashScale;
        Children.Add(_flash);

        Children.Add(_systems);
        _scrim.Fill = CreateScrimFill();
        this.Place(_scrim, CenterX - ScrimWidth / 2, ScrimCenterY - ScrimHeight / 2);
        (_nameLeft, var nameTop, _nameWidth) = BuildName();
        Children.Add(_name);
        BuildScanLine(nameTop);
        Children.Add(_scan);

        _greeting = PlaceCenteredText("Text.Base", GreetingTop);
        _greeting.FontSize = GreetingFontSize;
        _greeting.FontWeight = FontWeights.Light;
        _date = PlaceCenteredText("Text.HudLabel", DateTop);
    }

    /// <summary>
    /// Übernimmt die Systemzeilen. Darf in jedem Frame kommen: Unveränderte Zeilen kosten nur einen Vergleich, und eine
    /// fertig geladene Bibliothek springt sofort auf ihren Wert.
    /// </summary>
    public void SetStatus(IReadOnlyList<IntroStatusLine> lines)
    {
        if (HasSameStatus(lines)) return;
        while (_rows.Count < lines.Count) _rows.Add(new StatusRow(_systems, _rows.Count, _cyan));
        while (_rows.Count > lines.Count)
        {
            _rows[^1].Remove(_systems);
            _rows.RemoveAt(_rows.Count - 1);
        }
        _statusChars = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            _rows[i].Show(lines[i]);
            _statusChars += _rows[i].CharCount;
        }
    }

    /// <summary>Das Datum steht in Großbuchstaben wie alle HUD-Labels.</summary>
    public void SetGreeting(string greeting, string date)
    {
        _greeting.Text = greeting;
        _date.Text = date.ToUpperInvariant();
    }

    public void Render(IntroFrame frame)
    {
        double content = Math.Clamp(1 - frame.Exit / ContentFadeShare, 0, 1);
        _backdrop.Opacity = 1 - frame.Exit;
        RenderHud(frame);
        _flash.Opacity = frame.Flash * content;
        _flashScale.ScaleX = _flashScale.ScaleY = FlashMinScale + (1 - FlashMinScale) * (1 - frame.Flash);
        _grid.Opacity = content;
        _horizontalLinesScale.ScaleX = frame.GridDraw;
        _verticalLinesScale.ScaleY = frame.GridDraw;
        RenderSystems(frame.SystemsReveal, content);
        RenderName(frame, content);
        _greeting.Opacity = _date.Opacity = frame.GreetingOpacity * content;
    }

    private void RenderHud(IntroFrame frame)
    {
        double flight = _isMotionReduced ? 0 : frame.Exit;
        _hudScale.ScaleX = _hudScale.ScaleY = 1 - (1 - ExitScale) * flight;
        _hudShift.X = (ClockX - CenterX) * flight;
        _hudShift.Y = (ClockY - CenterY) * flight;
        // Beim Übergang kommen die Ringe wieder nach vorn, weil sie dann allein zur Uhr fliegen.
        _hud.Opacity = ComputeHudFade(frame.Exit) * (1 - RingsDimAtName * frame.NameReveal * (1 - flight));

        RenderCountIn(frame.CountInLit, frame.CountInTotal);
        _core.Opacity = frame.CoreGlow * (1 - CoreDimAtName * frame.NameReveal);
        _halo.Opacity = frame.CoreGlow * frame.CoreGlow;
        _haloScale.ScaleX = _haloScale.ScaleY = HaloMinScale + (1 - HaloMinScale) * frame.CoreGlow;
        _coreRing.Opacity = frame.RingsDraw;
        _coreRingScale.ScaleX = _coreRingScale.ScaleY = 1 + CoreBloom * frame.Flash;
        foreach (var ring in _rings)
        {
            ring.Shape.StrokeDashOffset = (1 - frame.RingsDraw) * ring.DrawLength;
            ring.Turn.Angle = frame.RingTurn * FullTurnDegrees * ring.TurnFactor;
        }
    }

    /// <summary>Fliegende Ringe verblassen erst am Ende des Flugs, sonst käme an der Uhr nichts an; stehende gehen mit dem Grund.</summary>
    private double ComputeHudFade(double exit) =>
        _isMotionReduced ? 1 - exit : Math.Clamp((1 - exit) / (1 - RingsFadeStart), 0, 1);

    /// <summary>Die Zahl der Striche steht erst mit den Einsätzen der Musik fest; neu gebaut wird nur, wenn sie sich ändert.</summary>
    private void RenderCountIn(int lit, int total)
    {
        if (_ticks.Count != total) BuildTicks(total);
        for (int i = 0; i < _ticks.Count; i++) _ticks[i].Opacity = i < lit ? 1 : UnlitTickOpacity;
    }

    /// <summary>Schreibmaschine über alle Zeilen: Jedes Zeichen braucht gleich lang, eine Zeile beginnt nach der vorigen.</summary>
    private void RenderSystems(double reveal, double opacity)
    {
        _systems.Opacity = opacity;
        int budget = (int)(reveal * _statusChars);
        foreach (var row in _rows) budget = row.Reveal(budget);
    }

    /// <summary>Die Buchstaben erscheinen dort, wo die Scanlinie gerade vorbeigezogen ist, deshalb zählt ihre Lage im Wort.</summary>
    private void RenderName(IntroFrame frame, double opacity)
    {
        _scrim.Opacity = frame.NameReveal * opacity;
        _name.Opacity = opacity;
        double written = frame.NameReveal * _nameWidth;
        foreach (var letter in _letters) letter.Letter.Opacity = Math.Clamp((written - letter.Left) / letter.Width, 0, 1);
        bool isScanning = frame.ScanLine is > 0 and < 1;
        _scan.Opacity = isScanning ? opacity : 0;
        _scanShift.X = _nameLeft + frame.ScanLine * _nameWidth;
    }

    /// <summary>Von unten nach oben: Lichthof, Einzähler-Ring, Ringe, Kern; die Striche des Einzählers kommen beim ersten Frame dazu.</summary>
    private void BuildHud()
    {
        _hud.RenderTransform = new TransformGroup { Children = { _hudScale, _hudShift } };
        _halo.SetResourceReference(Shape.FillProperty, "HudGlowBrush");
        _halo.RenderTransform = _haloScale;
        _hud.Children.Add(_halo);
        var track = CreateCircle(CountInRadius, CountInTrackThickness);
        track.Stroke = _cyan;
        track.Opacity = CountInTrackOpacity;
        _hud.Children.Add(track);
        foreach (var style in RingStyles) _rings.Add(PlaceRing(style));
        _core.Fill = CreateCoreFill();
        _hud.Children.Add(_core);
        _coreRing.Stroke = _cyan;
        _coreRing.RenderTransform = _coreRingScale;
        _hud.Children.Add(_coreRing);
    }

    private void BuildTicks(int total)
    {
        foreach (var tick in _ticks) _hud.Children.Remove(tick);
        _ticks.Clear();
        for (int i = 0; i < total; i++)
        {
            double angle = double.DegreesToRadians(FirstTickDegrees + FullTurnDegrees * i / total);
            var tick = new Line
            {
                X1 = CenterX + TickInnerRadius * Math.Cos(angle),
                Y1 = CenterY + TickInnerRadius * Math.Sin(angle),
                X2 = CenterX + TickOuterRadius * Math.Cos(angle),
                Y2 = CenterY + TickOuterRadius * Math.Sin(angle),
                Stroke = _cyan,
                StrokeThickness = TickThickness,
            };
            _ticks.Add(tick);
            _hud.Children.Add(tick);
        }
    }

    /// <summary>Die Linien laufen von der Mitte zu den Rändern, deshalb skalieren beide Scharen um den Mittelpunkt.</summary>
    private void BuildGrid()
    {
        var vertical = new StreamGeometry();
        using (var lines = vertical.Open())
        {
            for (double x = CenterX % GridSpacing; x <= MainWindow.StageWidth; x += GridSpacing)
            {
                lines.BeginFigure(new Point(x, 0), isFilled: false, isClosed: false);
                lines.LineTo(new Point(x, MainWindow.StageHeight), isStroked: true, isSmoothJoin: false);
            }
        }
        var horizontal = new StreamGeometry();
        using (var lines = horizontal.Open())
        {
            for (double y = CenterY % GridSpacing; y <= MainWindow.StageHeight; y += GridSpacing)
            {
                lines.BeginFigure(new Point(0, y), isFilled: false, isClosed: false);
                lines.LineTo(new Point(MainWindow.StageWidth, y), isStroked: true, isSmoothJoin: false);
            }
        }
        vertical.Freeze();
        horizontal.Freeze();
        var stroke = CreateGridStroke();
        _grid.Children.Add(new Path { Data = vertical, Stroke = stroke, StrokeThickness = GridThickness, RenderTransform = _verticalLinesScale });
        _grid.Children.Add(new Path { Data = horizontal, Stroke = stroke, StrokeThickness = GridThickness, RenderTransform = _horizontalLinesScale });
    }

    /// <summary>
    /// Der Ring wird über den Strichversatz gezeichnet: Hinter seinem Muster liegt eine Lücke über den ganzen Umfang,
    /// aus der ihn der Versatz herausschiebt. Das kostet je Frame nur eine Zahl statt einer neuen Geometrie.
    /// </summary>
    private DrawnRing PlaceRing(RingStyle style)
    {
        var ring = CreateCircle(style.Radius, style.Thickness);
        if (style.IsFaint) ring.SetResourceReference(Shape.StrokeProperty, "HudLineBrush");
        else ring.Stroke = _cyan;
        // WPF misst Striche in Strichstärken, deshalb wird auch der Umfang so gemessen.
        double circumference = 2 * Math.PI * style.Radius / style.Thickness;
        var dashes = new DoubleCollection(style.ArcsAndGaps.Select(degrees => degrees / FullTurnDegrees * circumference));
        dashes[^1] += circumference;
        dashes.Freeze();
        ring.StrokeDashArray = dashes;
        ring.StrokeDashCap = PenLineCap.Flat;
        var turn = new RotateTransform();
        ring.RenderTransform = turn;
        _hud.Children.Add(ring);
        return new DrawnRing(ring, turn, circumference, style.TurnFactor);
    }

    /// <summary>Kreis um den Mittelpunkt; der Radius meint die Mitte des Strichs, wie bei den Maßen der Ringe.</summary>
    private static Ellipse CreateCircle(double radius, double thickness)
    {
        double size = 2 * radius + thickness;
        var circle = new Ellipse { Width = size, Height = size, StrokeThickness = thickness, RenderTransformOrigin = new Point(0.5, 0.5) };
        SetLeft(circle, CenterX - size / 2);
        SetTop(circle, CenterY - size / 2);
        return circle;
    }

    /// <summary>Zeichenweise gesetzt, weil WPF keinen Zeichenabstand kennt und jedes Zeichen einzeln erscheinen soll.</summary>
    private (double Left, double Top, double Width) BuildName()
    {
        var style = (Style)Application.Current.FindResource("Text.HudWordmark");
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        double width = 0;
        foreach (char character in Wordmark)
        {
            var letter = new TextBlock { Text = character.ToString(), Style = style };
            letter.Measure(unbounded);
            if (_letters.Count > 0) width += LetterSpacing;
            _letters.Add((letter, width, letter.DesiredSize.Width));
            width += letter.DesiredSize.Width;
        }
        double left = CenterX - width / 2;
        double top = CenterY - MeasureCapsCenter(_letters[0].Letter);
        foreach (var (letter, offset, _) in _letters) _name.Place(letter, left + offset, top);
        return (left, top, width);
    }

    /// <summary>Die Großbuchstaben sollen mittig auf dem Kern sitzen, nicht die Zeilenbox mit ihrem Platz für Unterlängen.</summary>
    private static double MeasureCapsCenter(TextBlock letter)
    {
        var typeface = new Typeface(letter.FontFamily, letter.FontStyle, letter.FontWeight, letter.FontStretch);
        return (letter.FontFamily.Baseline - typeface.CapsHeight / 2) * letter.FontSize;
    }

    private void BuildScanLine(double nameTop)
    {
        double top = nameTop - ScanOverhang;
        double height = _letters[0].Letter.DesiredSize.Height + 2 * ScanOverhang;
        _scan.Place(new Rectangle { Width = ScanGlowWidth, Height = height, Fill = CreateScanGlow() }, -ScanGlowWidth / 2, top);
        _scan.Place(new Rectangle { Width = ScanCoreWidth, Height = height, Fill = _cyan }, -ScanCoreWidth / 2, top);
        _scan.RenderTransform = _scanShift;
    }

    /// <summary>Über die volle Breite der Bühne mittig gesetzt; so braucht der Text keine Messung, wenn er sich ändert.</summary>
    private TextBlock PlaceCenteredText(string styleKey, double top)
    {
        var text = new TextBlock { Width = MainWindow.StageWidth, TextAlignment = TextAlignment.Center };
        text.SetResourceReference(StyleProperty, styleKey);
        this.Place(text, 0, top);
        return text;
    }

    private bool HasSameStatus(IReadOnlyList<IntroStatusLine> lines)
    {
        if (lines.Count != _rows.Count) return false;
        for (int i = 0; i < lines.Count; i++)
        {
            if (_rows[i].Line != lines[i]) return false;
        }
        return true;
    }

    private Color TintCyan(byte alpha) => Color.FromArgb(alpha, _cyanColor.R, _cyanColor.G, _cyanColor.B);

    /// <summary>Weißer Lichtpunkt mit cyanfarbenem Rand, der ohne Kante in die Tinte übergeht.</summary>
    private Brush CreateCoreFill() => Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Colors.White, 0),
        new(_cyanColor, CoreWhiteShare),
        new(TintCyan(0), 1),
    }));

    /// <summary>Der Blitz soll blenden, aber keine Kante zeigen, deshalb läuft er von Weiß über Cyan ins Durchsichtige.</summary>
    private Brush CreateFlashFill() => Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Colors.White, 0),
        new(TintCyan(FlashCoreAlpha), FlashCoreShare),
        new(TintCyan(FlashFalloffAlpha), FlashFalloffShare),
        new(TintCyan(0), 1),
    }));

    /// <summary>Zur Mitte heller, an den Rändern fast weg: Das Raster soll Tiefe geben, nicht die Bühne vergittern.</summary>
    private Brush CreateGridStroke()
    {
        var center = new Point(0.5, CenterY / MainWindow.StageHeight);
        return Freeze(new RadialGradientBrush(TintCyan(GridCenterAlpha), TintCyan(GridEdgeAlpha)) { Center = center, GradientOrigin = center });
    }

    private Brush CreateScanGlow() => Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(TintCyan(0), 0),
        new(TintCyan(ScanGlowAlpha), 0.5),
        new(TintCyan(0), 1),
    }, new Point(0, 0), new Point(1, 0)));

    private Brush CreateScrimFill()
    {
        var ink = (Color)Application.Current.FindResource("InkColor");
        return Freeze(new RadialGradientBrush(Color.FromArgb(ScrimAlpha, ink.R, ink.G, ink.B), Color.FromArgb(0, ink.R, ink.G, ink.B)));
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static double[] RepeatArc(int count, double arc, double gap) =>
        Enumerable.Range(0, count).SelectMany(_ => new[] { arc, gap }).ToArray();

    /// <summary>Eine Systemzeile: Punkt, Label und Wert. Texte werden nur gesetzt, wenn sich die Zahl sichtbarer Zeichen ändert.</summary>
    private sealed class StatusRow
    {
        private readonly Brush _okBrush;
        private readonly Ellipse _dot = new() { Width = DotSize, Height = DotSize };
        private readonly TextBlock _label = new();
        private readonly TextBlock _value = new() { FontSize = ValueFontSize };
        private string _fullLabel = "";
        private string _fullValue = "";
        private int _shownLabel = -1;
        private int _shownValue = -1;

        public StatusRow(Canvas layer, int index, Brush okBrush)
        {
            _okBrush = okBrush;
            double top = SystemsTop + index * RowSpacing;
            _label.SetResourceReference(StyleProperty, "Text.HudLabel");
            _value.SetResourceReference(StyleProperty, "Text.Base");
            _value.SetResourceReference(TextBlock.FontFamilyProperty, "HudFont");
            layer.Place(_dot, SystemsLeft, top + DotTop);
            layer.Place(_label, SystemsLeft + LabelLeft, top + LabelTop);
            layer.Place(_value, SystemsLeft + ValueLeft, top);
        }

        public IntroStatusLine? Line { get; private set; }

        public int CharCount => _fullLabel.Length + _fullValue.Length;

        /// <summary>Was fehlt oder noch lädt, steht in Bernstein, damit es aus drei Metern ohne Lesen auffällt.</summary>
        public void Show(IntroStatusLine line)
        {
            Line = line;
            _fullLabel = line.Label.ToUpperInvariant();
            _fullValue = line.Value;
            _shownLabel = _shownValue = -1;
            _value.SetResourceReference(TextBlock.ForegroundProperty, line.IsOk ? "TextBrush" : "AmberBrush");
            if (line.IsOk) _dot.Fill = _okBrush;
            else _dot.SetResourceReference(Shape.FillProperty, "AmberBrush");
        }

        /// <summary>Zeigt so viele Zeichen, wie das Budget erlaubt, und gibt den Rest an die nächste Zeile weiter.</summary>
        public int Reveal(int budget)
        {
            int label = Math.Min(budget, _fullLabel.Length);
            int value = Math.Min(budget - label, _fullValue.Length);
            if (label != _shownLabel)
            {
                _label.Text = _fullLabel[..label];
                _shownLabel = label;
            }
            if (value != _shownValue)
            {
                _value.Text = _fullValue[..value];
                _shownValue = value;
            }
            _dot.Opacity = label > 0 ? 1 : 0;
            return budget - label - value;
        }

        public void Remove(Canvas layer)
        {
            layer.Children.Remove(_dot);
            layer.Children.Remove(_label);
            layer.Children.Remove(_value);
        }
    }
}
