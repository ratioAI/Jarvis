using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Library;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Jarvis.App.Windows;

/// <summary>
/// Installierte Store-Pakete des angemeldeten Kontos über WinRT. Ein kaputtes Paket kostet nur sich selbst; bricht
/// die Aufzählung ab, gilt, was bis dahin gelesen wurde.
/// </summary>
public sealed class PackageSource : IPackageSource
{
    /// <summary>Leere SID heißt für PackageManager: das angemeldete Konto, ohne Adminrechte.</summary>
    private const string CurrentUser = "";

    private readonly Action<string> _reportProblem;

    /// <param name="reportProblem">Bekommt Lesefehler bei Store-Paketen; die Bibliotheksprüfung schreibt sie zusätzlich in ihren Bericht.</param>
    public PackageSource(Action<string> reportProblem) => _reportProblem = reportProblem;

    public IReadOnlyList<InstalledPackage> GetPackages()
    {
        var packages = new List<InstalledPackage>();
        try
        {
            foreach (var package in new PackageManager().FindPackagesForUser(CurrentUser))
            {
                if (package.IsFramework || package.IsResourcePackage) continue;
                if (Read(package) is { } installed) packages.Add(installed);
            }
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            _reportProblem($"Store-Pakete nur teilweise gelesen ({packages.Count}): {ex.Message}");
        }
        return packages;
    }

    private InstalledPackage? Read(Package package)
    {
        // Der Name steht vor dem Ordner fest, damit die Meldung sagt, welches Paket fehlt; auch er kann scheitern.
        string? familyName = null;
        try
        {
            familyName = package.Id.FamilyName;
            return new InstalledPackage(familyName, package.InstalledLocation.Path);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException)
        {
            _reportProblem($"Store-Paket {familyName ?? "ohne Namen"} übersprungen: {ex.Message}");
            return null;
        }
    }
}
