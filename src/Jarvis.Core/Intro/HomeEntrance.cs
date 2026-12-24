namespace Jarvis.Core.Intro;

/// <summary>So baut sich der Startbildschirm nach dem Start auf: Schlag für Schlag und Kachel für Kachel.</summary>
public static class HomeEntrance
{
    /// <summary>Abstand zweier Einsätze; ein halber Schlag bei dem Tempo, für das der Start komponiert ist.</summary>
    public const double BeatSeconds = 0.267;
    public const double TopBarBeat = 2;
    public const double TitleBeat = 2;
    public const double HintsBeat = 3;
    /// <summary>Der Fokusrahmen kommt, sobald seine Kachel fast steht; sonst liefe er ihr sichtbar hinterher.</summary>
    public const double FocusBeat = 4;
    /// <summary>So weit steigen die Kacheln beim Erscheinen auf, in Einheiten der Bühne.</summary>
    public const double TileRise = 90;

    private const double FirstRowBeat = 3;
    private const double BeatsPerRow = 2;
    private const double TileDelaySeconds = 0.06;
    private const double RevealSeconds = 0.45;
    /// <summary>Was darüber hinausgeht, liegt außerhalb des Bildschirms und erscheint mit der letzten sichtbaren Kachel.</summary>
    private const int LastVisibleRow = 1;
    private const int LastVisibleTile = 8;

    /// <summary>Ab dieser Zeit steht alles.</summary>
    public const double LengthSeconds =
        (FirstRowBeat + LastVisibleRow * BeatsPerRow) * BeatSeconds + LastVisibleTile * TileDelaySeconds + RevealSeconds;

    /// <summary>Anteil, zu dem ein Element zu sehen ist, das mit dem Schlag <paramref name="beat"/> einsetzt.</summary>
    public static double ComputeReveal(double sinceTakeoff, double beat) =>
        Ease.Out((sinceTakeoff - beat * BeatSeconds) / RevealSeconds);

    public static double ComputeRowReveal(double sinceTakeoff, int row) =>
        ComputeReveal(sinceTakeoff, FirstRowBeat + Math.Min(row, LastVisibleRow) * BeatsPerRow);

    public static double ComputeTileReveal(double sinceTakeoff, int row, int index) =>
        ComputeRowReveal(sinceTakeoff - Math.Min(index, LastVisibleTile) * TileDelaySeconds, row);
}
