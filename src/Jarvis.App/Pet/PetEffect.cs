using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using Jarvis.Core.Pet;

namespace Jarvis.App.Pet;

/// <summary>
/// Zeichnet das Haustier auf der Grafikkarte zwischen zwei seiner Bilder und in seinem Licht (Assets\Pet\PetMotion.fx).
/// So bewegt es sich so oft, wie der Bildschirm zeichnet, obwohl es nur zwölf Bilder je Sekunde gibt.
/// </summary>
internal sealed class PetEffect : ShaderEffect
{
    private static readonly PixelShader Shader = new() { UriSource = new Uri("pack://application:,,,/Jarvis;component/Assets/Pet/PetMotion.ps") };

    // Die Nummern sind die Register s0 bis s5 und c0 bis c6 in PetMotion.fx.
    private static readonly DependencyProperty HereProperty = Texture(nameof(Here), 0);
    private static readonly DependencyProperty NextProperty = Texture(nameof(Next), 1);
    private static readonly DependencyProperty UnderProperty = Texture(nameof(Under), 2);
    private static readonly DependencyProperty HereLightProperty = Texture(nameof(HereLight), 3);
    private static readonly DependencyProperty NextLightProperty = Texture(nameof(NextLight), 4);
    private static readonly DependencyProperty MotionProperty = Texture(nameof(Motion), 5);
    private static readonly DependencyProperty AreaProperty = Constant("Area", 0);
    private static readonly DependencyProperty PictureProperty = Constant("Picture", 1);
    private static readonly DependencyProperty MomentProperty = Constant("Moment", 2);
    private static readonly DependencyProperty FrontProperty = Constant("Front", 3);
    private static readonly DependencyProperty BehindProperty = Constant("Behind", 4);
    private static readonly DependencyProperty LeftProperty = Constant("Left", 5);
    private static readonly DependencyProperty NearProperty = Constant("Near", 6);

    public PetEffect()
    {
        PixelShader = Shader;
        foreach (var property in new[]
        {
            HereProperty, NextProperty, UnderProperty, HereLightProperty, NextLightProperty, MotionProperty,
            AreaProperty, PictureProperty, MomentProperty, FrontProperty, BehindProperty, LeftProperty, NearProperty,
        }) UpdateShaderValue(property);
        Illuminate(PetLight.Calm);
    }

    /// <summary>Nur die Grafikkarte kann so zeichnen; ohne sie oder am Fernzugriff bleibt es bei den einzelnen Bildern.</summary>
    public static bool IsSupported => RenderCapability.IsPixelShaderVersionSupported(3, 0);

    public Brush? Here { get => Get(HereProperty); set => SetValue(HereProperty, value); }
    public Brush? Next { get => Get(NextProperty); set => SetValue(NextProperty, value); }
    public Brush? Under { get => Get(UnderProperty); set => SetValue(UnderProperty, value); }
    public Brush? HereLight { get => Get(HereLightProperty); set => SetValue(HereLightProperty, value); }
    public Brush? NextLight { get => Get(NextLightProperty); set => SetValue(NextLightProperty, value); }
    public Brush? Motion { get => Get(MotionProperty); set => SetValue(MotionProperty, value); }

    /// <summary>Größe eines Bilds und um wie viele Bildpunkte das nächste und das untere daneben stehen.</summary>
    public void Arrange(Rect area, Size picture, double nextShift, double underShift)
    {
        SetValue(AreaProperty, new Point4D(area.X, area.Y, area.Width, area.Height));
        SetValue(PictureProperty, new Point4D(picture.Width, picture.Height, nextShift, underShift));
    }

    /// <param name="range">So weit bewegt sich eine Stelle beim vollen Ausschlag der Bewegungskarte.</param>
    /// <param name="mix">Anteil des Bilds über dem unteren.</param>
    public void MoveTo(double progress, double range, double mix) => SetValue(MomentProperty, new Point4D(progress, range, mix, 0));

    public void Illuminate(PetLight light)
    {
        SetValue(FrontProperty, ToPoint(light.Front));
        SetValue(BehindProperty, ToPoint(light.Behind));
        SetValue(LeftProperty, ToPoint(light.Left));
        SetValue(NearProperty, ToPoint(light.Near));
    }

    private Brush? Get(DependencyProperty property) => (Brush?)GetValue(property);

    private static Point4D ToPoint(LightColor color) => new(color.Red, color.Green, color.Blue, 1);

    private static DependencyProperty Texture(string name, int register) =>
        RegisterPixelShaderSamplerProperty(name, typeof(PetEffect), register, SamplingMode.Bilinear);

    private static DependencyProperty Constant(string name, int register) =>
        DependencyProperty.Register(name, typeof(Point4D), typeof(PetEffect), new UIPropertyMetadata(default(Point4D), PixelShaderConstantCallback(register)));
}
