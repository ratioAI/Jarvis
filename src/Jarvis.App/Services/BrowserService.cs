using Jarvis.App.Pages;

namespace Jarvis.App.Services;

/// <summary>Hält die eine Browserseite am Leben, damit Tabs und Proxy das Verlassen des Browsers überstehen.</summary>
public sealed class BrowserService : IBrowserService
{
    private readonly ConsoleContext _context;
    private BrowserPage? _page;

    public BrowserService(ConsoleContext context) => _context = context;

    public bool IsOpen => _page is not null;

    public bool IsPlayingSound => _page is { IsPlayingSound: true };

    /// <summary>Webseiten bringen oft eigenen Ton mit, etwa Videos; die Startmusik soll sie nicht übertönen.</summary>
    public void Open(string? url = null, BrowserMode mode = BrowserMode.Normal)
    {
        _context.FadeOutStartMusic();
        _page ??= new BrowserPage(_context);
        _page.Open(url, mode);
        if (!ReferenceEquals(_context.Navigator.CurrentPage, _page)) _context.Navigator.Navigate(_page);
    }
}
