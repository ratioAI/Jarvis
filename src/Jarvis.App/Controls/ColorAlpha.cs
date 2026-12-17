using System.Windows.Media;

namespace Jarvis.App.Controls;

/// <summary>HUD-Farben stehen in vielen Deckkräften und laufen oft ins Durchsichtige aus; so bleibt jede Stufe ein Ausdruck.</summary>
internal static class ColorAlpha
{
    public static Color WithAlpha(this Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
