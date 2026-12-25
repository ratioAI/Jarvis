using System;
using Microsoft.Web.WebView2.Core;
using Jarvis.Core.Browser;

namespace Jarvis.App.Browser;

/// <summary>Beantwortet Anfragen an Werbenetze selbst und leer, bevor sie das Netz erreichen.</summary>
internal static class AdBlocker
{
    /// <summary>„Kein Inhalt“ gilt als Erfolg: Seiten laufen weiter, ein Werberahmen bleibt leer statt eine Fehlerseite zu zeigen.</summary>
    private const int NoContent = 204;
    private const string AllowAnyOrigin = "Access-Control-Allow-Origin: *";

    /// <param name="isOn">Wird bei jeder Anfrage gefragt, damit der Schalter ohne neuen Tab wirkt.</param>
    public static void Attach(CoreWebView2 core, Func<bool> isOn)
    {
        foreach (string pattern in AdBlockList.UrlPatterns)
            core.AddWebResourceRequestedFilter(pattern, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, e) =>
        {
            if (!isOn() || !AdBlockList.Contains(e.Request.Uri)) return;
            e.Response = core.Environment.CreateWebResourceResponse(null, NoContent, "No Content", AllowAnyOrigin);
        };
    }
}
