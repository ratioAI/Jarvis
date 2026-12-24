using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Jarvis.App.Controls;
using Jarvis.App.Pages.Home;
using Jarvis.Core.Intro;
using Jarvis.Core.Pet;

namespace Jarvis.App.Shell;

/// <summary>
/// Setzt die Bilder des Starts auf der Bühne um: führt die Kamera, schaltet die Lichter im Zimmer, beleuchtet das Haustier
/// und baut den Startbildschirm auf. Der liegt von Anfang an fertig darunter und lädt schon.
/// </summary>
internal sealed class IntroStage
{
    /// <summary>Lampenlicht, verglichen mit Tageslicht: Der Start spielt immer am Abend, auch wenn danach der Tag kommt.</summary>
    private static readonly LightColor LampLight = new(0.75, 0.48, 0.27);

    private readonly MainWindow _window;
    private readonly HomePage? _home;
    private readonly IntroCamera _camera = new();
    private readonly Rectangle _curtain = new() { Fill = Brushes.Black };
    private RoomLights? _lights;

    /// <summary>Muss vor dem ersten Zeigen des Fensters kommen, damit der Startbildschirm nie ohne Start aufblitzt.</summary>
    public IntroStage(MainWindow window)
    {
        _window = window;
        _home = window.CurrentPage as HomePage;
        window.IntroLayer.Children.Add(_curtain);
        window.IntroLayer.Visibility = Visibility.Visible;
        window.HoldToasts();
        window.Room.RenderTransform = _camera.View;
        window.Pet.RenderTransform = _camera.View;
    }

    /// <param name="images">Aufnahmen aus <see cref="RoomLights.LoadImages"/>.</param>
    public void SetLights(IReadOnlyList<BitmapSource> images) => _lights = _window.Room.AddLights(images);

    public void Render(IntroFrame frame)
    {
        _camera.MoveTo(frame.Flight);
        _lights?.Render(frame);
        _curtain.Opacity = frame.Curtain;
        _window.Pet.Illuminate(_window.Pet.IsInDaylight ? frame.PetLight.Tinted(LampLight * (1 - frame.Settled) + LightColor.White * frame.Settled) : frame.PetLight);
        _window.Room.ShadeOpacity = HomeEntrance.ComputeReveal(frame.SinceTakeoff, HomeEntrance.TitleBeat);
        _window.TopBar.Opacity = HomeEntrance.ComputeReveal(frame.SinceTakeoff, HomeEntrance.TopBarBeat);
        _window.Hints.Opacity = HomeEntrance.ComputeReveal(frame.SinceTakeoff, HomeEntrance.HintsBeat);
        _window.FocusLayer.Opacity = HomeEntrance.ComputeReveal(frame.SinceTakeoff, HomeEntrance.FocusBeat);
        _home?.ShowEntrance(frame.SinceTakeoff);
    }

    /// <summary>Ab hier ist der Startbildschirm bedienbar, auch wenn die letzten Kacheln noch aufsteigen.</summary>
    public void Land()
    {
        _window.IntroLayer.IsHitTestVisible = false;
        _window.ReleaseToasts();
        // Das Aktivieren des Fensters kann der Seite während des Starts den Fokus genommen haben.
        if (_window.CurrentSheet is null) _window.CurrentPage?.OnShown();
    }

    public void Leave()
    {
        if (_lights is not null) _window.Room.RemoveLights(_lights);
        _lights = null;
        _window.IntroLayer.Children.Clear();
        _window.IntroLayer.Visibility = Visibility.Collapsed;
        _window.Room.RenderTransform = Transform.Identity;
        _window.Pet.RenderTransform = Transform.Identity;
    }
}
