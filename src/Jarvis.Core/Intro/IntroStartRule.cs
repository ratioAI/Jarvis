namespace Jarvis.Core.Intro;

/// <summary>
/// Entscheidet, wann aus dem dunklen Zimmer der Start wird: erst wenn Lied, Lichter und Haustier ganz geladen sind. Gleich nach
/// dem Hochfahren kann das dauern, und was zu spät käme, fehlte mitten im Lied.
/// </summary>
public static class IntroStartRule
{
    /// <summary>So lange ist das dunkle Zimmer still zu sehen, auch wenn alles schon bereit ist.</summary>
    private static readonly TimeSpan DarkRoom = TimeSpan.FromSeconds(1.8);
    /// <summary>Danach geht es ohne das weiter, was noch fehlt, etwa weil ein Laufwerk nicht antwortet.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    /// <param name="sinceBegin">Zeit, seit die Konsole den Start zeigt.</param>
    /// <param name="sinceCurtain">Zeit, seit das dunkle Zimmer zu sehen ist.</param>
    public static bool ShouldBegin(TimeSpan sinceBegin, TimeSpan sinceCurtain, bool isLoaded) =>
        sinceCurtain >= DarkRoom && (isLoaded || sinceBegin >= Patience);
}
