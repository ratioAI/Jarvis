using Jarvis.Core.Pet;

namespace Jarvis.Core.Intro;

/// <summary>Zustand aller Elemente des Starts zu einem Zeitpunkt. Anteile laufen von 0 bis 1.</summary>
public sealed record IntroFrame
{
    /// <summary>Schwarz vor allem; schließt sich nur beim Überspringen.</summary>
    public required double Curtain { get; init; }
    /// <summary>Weg der Kamera von der Ansicht des Zimmers (0) zum Startbildschirm (1).</summary>
    public required double Flight { get; init; }
    /// <summary>Helligkeit jedes Lichts, in der Reihenfolge von <see cref="LightCircuit"/>.</summary>
    public required IReadOnlyList<double> Lights { get; init; }
    /// <summary>Ruhiges Licht im ganzen Zimmer; geht mit dem großen Einsatz an.</summary>
    public required double RoomLight { get; init; }
    /// <summary>Wie weit das Lichterspiel dem gleichbleibenden Licht des Startbildschirms gewichen ist.</summary>
    public required double Settled { get; init; }
    /// <summary>Licht auf dem Haustier; bis zum Einsatz ist es nur ein Umriss.</summary>
    public required PetLight PetLight { get; init; }
    /// <summary>Sekunden seit dem Abflug; danach richtet sich <see cref="HomeEntrance"/>.</summary>
    public required double SinceTakeoff { get; init; }
    public required bool IsFinished { get; init; }
}
