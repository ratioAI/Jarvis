namespace Jarvis.Core.Intro;

/// <summary>Begrüßung unter dem Schriftzug des Intros, nach Tageszeit und optional mit Namen.</summary>
public static class Greeting
{
    private const int MorningFromHour = 5;
    private const int DayFromHour = 11;
    private const int EveningFromHour = 18;

    /// <summary>Nachts bleibt es beim Abend, weil „Gute Nacht“ ein Abschied ist und kein Gruß.</summary>
    public static string Compose(DateTime now, string? name)
    {
        string greeting = now.Hour switch
        {
            >= MorningFromHour and < DayFromHour => "Guten Morgen",
            >= DayFromHour and < EveningFromHour => "Guten Tag",
            _ => "Guten Abend",
        };
        return string.IsNullOrWhiteSpace(name) ? greeting : $"{greeting}, {name.Trim()}";
    }
}
