using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Jarvis.Core.Pet;

namespace Jarvis.Preview;

/// <summary>
/// Erzeugt Bildfolgen für das Haustier aus Grundformen. Die Konsole bringt keine Bilder mit und die Vorschau liest nie
/// den echten Ordner; mit dieser Figur lassen sich Lage und Ablauf trotzdem ansehen. Auf ihr steht, welche Folge
/// und welches Bild gerade läuft.
/// </summary>
internal static class PetPlaceholder
{
    private const int Fps = 12;
    private const int Width = 1040;
    private const int Height = 760;
    private const int FeetY = 723;
    private const int FigureHeight = 600;

    /// <summary>Links ist mehr Platz: Im Liegen streckt sich das Haustier dorthin.</summary>
    private const double CenterX = 600;
    private const double BodyWidth = 320;
    private const double BodyTop = 330;
    private const double BodyRadius = 90;
    private const double HeadRadius = 108;
    private const double HeadCenterY = 262;
    private const double EarTipY = FeetY - FigureHeight;
    private const double EyeOffsetX = 42;
    private const double EyeRadius = 12;

    private const double TurnShift = 60;
    private const double LookUpShift = 30;
    private static readonly Dictionary<string, double> HeadDrops = new()
    {
        [PetClips.Sit] = 0,
        [PetClips.Lie] = 30,
        [PetClips.Sleep] = 60,
        [PetClips.SideUp] = 45,
        [PetClips.Side] = 75,
        [PetClips.Loaf] = 40,
        [PetClips.Curl] = 80,
        [PetClips.Back] = 85,
        [PetClips.Stand] = -10,
        [PetClips.Stroked] = -30,
        [PetClips.StrokedLie] = 10,
        [PetClips.StrokedStand] = -40,
        [PetClips.LookingUp] = -LookUpShift,
        [PetClips.LookingAtYou] = -LookUpShift,
        [PetClips.LookingUpStand] = -10 - LookUpShift,
    };
    /// <summary>So weit läuft die Figur nach links und wieder zurück, in Bildpunkten.</summary>
    private const double WalkDistance = 1200;
    private const double BallStartX = -700;
    private const double BallCenterY = 681;
    private static readonly PetToy Toy = new(24, 72);
    private const double BreathLift = 4;

    private static readonly Brush Fill = Frozen(Color.FromRgb(0x36, 0xC8, 0xF4));
    private static readonly Brush Ink = Frozen(Color.FromRgb(0x0A, 0x22, 0x30));
    private static readonly Typeface LabelFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static readonly IReadOnlyList<PetClip> All =
    [
        new(PetClips.Sit, 96, true, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.Blink, 5, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.SlowBlink, 40, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.LickNose, 13, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.TurnRight, 30, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.TurnLeft, 30, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.LookUp, 12, false, 7, PetClips.Sit, PetClips.Sit),
        new(PetClips.LookAtYou, 12, false, 7, PetClips.Sit, PetClips.Sit),
        new(PetClips.LookingUp, 36, true, null, PetClips.LookingUp, PetClips.LookingUp),
        new(PetClips.LookingAtYou, 36, true, null, PetClips.LookingAtYou, PetClips.LookingAtYou),
        new(PetClips.GazeLeft, 60, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.GazeRight, 60, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.Listen, 84, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.GazeDown, 96, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.TailTwitch, 24, false, null, PetClips.Sit, PetClips.Sit),
        new(PetClips.LieDown, 112, false, null, PetClips.Sit, PetClips.Lie),
        new(PetClips.Lie, 72, true, null, PetClips.Lie, PetClips.Lie),
        new(PetClips.GazeLeftLie, 54, false, null, PetClips.Lie, PetClips.Lie),
        new(PetClips.GazeRightLie, 54, false, null, PetClips.Lie, PetClips.Lie),
        new(PetClips.ListenLie, 66, false, null, PetClips.Lie, PetClips.Lie),
        new(PetClips.GazeDownLie, 84, false, null, PetClips.Lie, PetClips.Lie),
        new(PetClips.SitUp, 32, false, null, PetClips.Lie, PetClips.Sit),
        new(PetClips.FallAsleep, 44, false, null, PetClips.Lie, PetClips.Sleep),
        new(PetClips.Sleep, 44, true, null, PetClips.Sleep, PetClips.Sleep),
        new(PetClips.SleepEar, 44, false, null, PetClips.Sleep, PetClips.Sleep),
        new(PetClips.Wake, 30, false, null, PetClips.Sleep, PetClips.Lie),
        new(PetClips.StartleLying, 36, false, null, PetClips.Sleep, PetClips.Lie),
        new(PetClips.RollOver, 50, false, null, PetClips.Lie, PetClips.SideUp),
        new(PetClips.FlopOver, 36, false, null, PetClips.Lie, PetClips.SideUp),
        new(PetClips.SideUp, 72, true, null, PetClips.SideUp, PetClips.SideUp),
        new(PetClips.GazeSideUp, 56, false, null, PetClips.SideUp, PetClips.SideUp),
        new(PetClips.SettleSide, 44, false, null, PetClips.SideUp, PetClips.Side),
        new(PetClips.Side, 44, true, null, PetClips.Side, PetClips.Side),
        new(PetClips.SideEar, 44, false, null, PetClips.Side, PetClips.Side),
        new(PetClips.WakeSide, 26, false, null, PetClips.Side, PetClips.SideUp),
        new(PetClips.StartleSide, 36, false, null, PetClips.Side, PetClips.SideUp),
        new(PetClips.RiseSide, 35, false, null, PetClips.SideUp, PetClips.Lie),
        new(PetClips.TuckPaws, 30, false, null, PetClips.Lie, PetClips.Loaf),
        new(PetClips.Loaf, 44, true, null, PetClips.Loaf, PetClips.Loaf),
        new(PetClips.LoafEar, 44, false, null, PetClips.Loaf, PetClips.Loaf),
        new(PetClips.UntuckPaws, 28, false, null, PetClips.Loaf, PetClips.Lie),
        new(PetClips.StartleLoaf, 38, false, null, PetClips.Loaf, PetClips.Lie),
        new(PetClips.StretchLie, 50, false, null, PetClips.Lie, PetClips.Lie),
        new(PetClips.CurlUp, 44, false, null, PetClips.Lie, PetClips.Curl),
        new(PetClips.Curl, 44, true, null, PetClips.Curl, PetClips.Curl),
        new(PetClips.CurlEar, 44, false, null, PetClips.Curl, PetClips.Curl),
        new(PetClips.Uncurl, 38, false, null, PetClips.Curl, PetClips.Lie),
        new(PetClips.StartleCurl, 50, false, null, PetClips.Curl, PetClips.Lie),
        new(PetClips.RollBack, 42, false, null, PetClips.SideUp, PetClips.Back),
        new(PetClips.Back, 44, true, null, PetClips.Back, PetClips.Back),
        new(PetClips.BackEar, 44, false, null, PetClips.Back, PetClips.Back),
        new(PetClips.WakeBack, 32, false, null, PetClips.Back, PetClips.SideUp),
        new(PetClips.StartleBack, 36, false, null, PetClips.Back, PetClips.SideUp),
        new(PetClips.StandUp, 27, false, null, PetClips.Sit, PetClips.Stand),
        new(PetClips.SitDown, 27, false, null, PetClips.Stand, PetClips.Sit),
        new(PetClips.Stand, 72, true, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.LookUpStand, 12, false, 7, PetClips.Stand, PetClips.Stand),
        new(PetClips.LookingUpStand, 36, true, null, PetClips.LookingUpStand, PetClips.LookingUpStand),
        new(PetClips.GazeLeftStand, 56, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.GazeRightStand, 56, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.GazeDownStand, 72, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.LookAround, 81, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.Arch, 40, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.Bow, 53, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.Circle, 67, false, null, PetClips.Stand, PetClips.Stand),
        new(PetClips.Lower, 41, false, null, PetClips.Stand, PetClips.Lie),
        new(PetClips.Stroll, 224, false, null, PetClips.Sit, PetClips.Sit) { Shift = Walk(224) },
        new(PetClips.Ball, 268, false, null, PetClips.Sit, PetClips.Sit) { Shift = Walk(268), Ball = Roll(268) },
        new(PetClips.BallLie, 100, false, null, PetClips.Lie, PetClips.Lie) { Ball = Roll(100) },
        new(PetClips.StrokeBegin, 16, false, null, PetClips.Sit, PetClips.Stroked),
        new(PetClips.Stroked, 48, true, null, PetClips.Stroked, PetClips.Stroked),
        new(PetClips.StrokeEnd, 24, false, null, PetClips.Stroked, PetClips.Sit),
        new(PetClips.StrokeBeginLie, 16, false, null, PetClips.Lie, PetClips.StrokedLie),
        new(PetClips.StrokedLie, 48, true, null, PetClips.StrokedLie, PetClips.StrokedLie),
        new(PetClips.StrokeEndLie, 24, false, null, PetClips.StrokedLie, PetClips.Lie),
        new(PetClips.StrokeBeginStand, 16, false, null, PetClips.Stand, PetClips.StrokedStand),
        new(PetClips.StrokedStand, 48, true, null, PetClips.StrokedStand, PetClips.StrokedStand),
        new(PetClips.StrokeEndStand, 24, false, null, PetClips.StrokedStand, PetClips.Stand),
        new(PetClips.StrokeSideUp, 46, false, null, PetClips.SideUp, PetClips.SideUp),
        new(PetClips.StrokeSleep, 44, false, null, PetClips.Sleep, PetClips.Sleep),
        new(PetClips.StrokeSide, 44, false, null, PetClips.Side, PetClips.Side),
        new(PetClips.StrokeLoaf, 44, false, null, PetClips.Loaf, PetClips.Loaf),
        new(PetClips.StrokeCurl, 44, false, null, PetClips.Curl, PetClips.Curl),
        new(PetClips.StrokeBack, 44, false, null, PetClips.Back, PetClips.Back),
    ];

    /// <summary>Zwei Bilder reichen für ein Standbild der Vorschau.</summary>
    public static readonly IReadOnlyList<PetClip> Still = [new(PetClips.Sit, 2, true, null, PetClips.Sit, PetClips.Sit)];

    /// <summary>Schreibt pet.json und alle Bilder der genannten Folgen nach <paramref name="folder"/>.</summary>
    public static void Write(string folder, IReadOnlyList<PetClip> clips)
    {
        Directory.CreateDirectory(folder);
        var list = new JsonArray();
        foreach (var clip in clips)
        {
            var entry = new JsonObject
            {
                ["name"] = clip.Name,
                ["frames"] = clip.Frames,
                ["loop"] = clip.Loop,
                ["hold"] = clip.Hold,
                ["start"] = clip.Start,
                ["end"] = clip.End,
            };
            if (clip.Shift is { } shift) entry["x"] = JsonSerializer.SerializeToNode(shift);
            if (clip.Ball is { } ball)
                entry["ball"] = JsonSerializer.SerializeToNode(ball.Select(spot => spot is { } at ? new[] { at.X, at.Y, at.Number } : null));
            list.Add(entry);
            Directory.CreateDirectory(Path.Combine(folder, clip.Name));
            for (int number = 1; number <= clip.Frames; number++)
                WritePng(Draw(clip, number), PetManifest.FramePath(folder, new PetFrame(clip.Name, number)));
        }
        var manifest = new JsonObject
        {
            ["version"] = 1,
            ["fps"] = Fps,
            ["width"] = Width,
            ["height"] = Height,
            ["feet_y"] = FeetY,
            ["height_px"] = FigureHeight,
            ["clips"] = list,
        };
        if (clips.Any(clip => clip.Ball is not null))
        {
            manifest["ball"] = new JsonObject { ["frames"] = Toy.Frames, ["size"] = Toy.Size };
            Directory.CreateDirectory(Path.Combine(folder, PetManifest.BallFolder));
            for (int number = 1; number <= Toy.Frames; number++)
                WritePng(DrawBall(number), PetManifest.FramePath(folder, new PetFrame(PetManifest.BallFolder, number)));
        }
        File.WriteAllText(
            Path.Combine(folder, PetManifest.FileName),
            manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static int[] Walk(int frames) =>
        [.. Enumerable.Range(0, frames).Select(i => -(int)Math.Round(WalkDistance * Math.Sin(Math.PI * i / (frames - 1))))];

    /// <summary>Der Ball liegt links, bis die Figur in der Mitte der Folge bei ihm ist, und rollt dann davon.</summary>
    private static PetBall?[] Roll(int frames)
    {
        const int pixelsPerFrame = 80;
        return [.. Enumerable.Range(0, frames).Select(i =>
        {
            int rolled = Math.Max(0, i - frames / 2);
            double x = BallStartX - rolled * pixelsPerFrame;
            return x < -2700 ? (PetBall?)null : new PetBall((int)x, (int)BallCenterY, rolled * 7 % Toy.Frames + 1);
        })];
    }

    private static RenderTargetBitmap DrawBall(int number)
    {
        double half = Toy.Size / 2.0, angle = -2 * Math.PI * (number - 1) / Toy.Frames;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var center = new Point(half, half);
            dc.DrawEllipse(Fill, null, center, half - 6, half - 6);
            dc.DrawLine(new Pen(Ink, 5), center, new Point(half + (half - 12) * Math.Cos(angle), half + (half - 12) * Math.Sin(angle)));
        }
        var bitmap = new RenderTargetBitmap(Toy.Size, Toy.Size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static RenderTargetBitmap Draw(PetClip clip, int number)
    {
        // 0 am Anfang und am Ende der Folge, 1 in der Mitte: Jede Bewegung kehrt zur Grundhaltung zurück.
        double swing = clip.Frames > 1 ? Math.Sin(Math.PI * (number - 1) / (clip.Frames - 1)) : 0;
        double progress = clip.Frames > 1 ? (number - 1) / (clip.Frames - 1.0) : 0;
        double breath = clip.Loop ? BreathLift * Math.Sin(2 * Math.PI * (number - 1) / clip.Frames) : 0;

        double headX = clip.Name switch
        {
            PetClips.TurnLeft or PetClips.GazeLeft or PetClips.GazeLeftLie or PetClips.GazeLeftStand => -TurnShift * swing,
            PetClips.TurnRight or PetClips.GazeRight or PetClips.GazeRightLie or PetClips.GazeRightStand or PetClips.GazeSideUp => TurnShift * swing,
            _ => 0,
        };
        double headY = -breath + HeadDrops[clip.Start] + (HeadDrops[clip.End] - HeadDrops[clip.Start]) * progress;
        if (clip.Name is PetClips.LookUp or PetClips.LookAtYou or PetClips.LookUpStand or PetClips.Listen or PetClips.ListenLie) headY -= LookUpShift * swing;
        if (clip.Name is PetClips.GazeDown or PetClips.GazeDownLie or PetClips.GazeDownStand) headY += LookUpShift * swing;
        bool eyesShut = clip.Name switch
        {
            PetClips.Blink or PetClips.SlowBlink or PetClips.StrokeSideUp => swing > 0.5,
            _ => (progress > 0.5 ? clip.End : clip.Start) is PetClips.Stroked or PetClips.StrokedLie or PetClips.StrokedStand or PetClips.Sleep or PetClips.Side or PetClips.Loaf or PetClips.Curl or PetClips.Back,
        };

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var head = new Point(CenterX + headX, HeadCenterY + headY);
            dc.DrawRoundedRectangle(Fill, null,
                new Rect(CenterX - BodyWidth / 2, BodyTop - breath, BodyWidth, FeetY - BodyTop + breath), BodyRadius, BodyRadius);
            DrawEar(dc, head, side: -1);
            DrawEar(dc, head, side: 1);
            dc.DrawEllipse(Fill, null, head, HeadRadius, HeadRadius);
            foreach (int side in new[] { -1, 1 })
            {
                var eye = new Point(head.X + side * EyeOffsetX, head.Y - 8);
                if (eyesShut) dc.DrawLine(new Pen(Ink, 5), new Point(eye.X - EyeRadius, eye.Y), new Point(eye.X + EyeRadius, eye.Y));
                else dc.DrawEllipse(Ink, null, eye, EyeRadius, EyeRadius);
            }
            var label = new FormattedText(
                FormattableString.Invariant($"{clip.Name} {number}/{clip.Frames}"),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelFace, 34, Ink, pixelsPerDip: 1);
            dc.DrawText(label, new Point(CenterX - label.Width / 2, 520));
        }
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static void DrawEar(DrawingContext dc, Point head, int side)
    {
        var ear = new StreamGeometry();
        using (var path = ear.Open())
        {
            path.BeginFigure(new Point(head.X + side * 100, head.Y - 20), isFilled: true, isClosed: true);
            path.LineTo(new Point(head.X + side * 88, EarTipY + (head.Y - HeadCenterY)), isStroked: false, isSmoothJoin: false);
            path.LineTo(new Point(head.X + side * 30, head.Y - 90), isStroked: false, isSmoothJoin: false);
        }
        ear.Freeze();
        dc.DrawGeometry(Fill, null, ear);
    }

    private static void WritePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
