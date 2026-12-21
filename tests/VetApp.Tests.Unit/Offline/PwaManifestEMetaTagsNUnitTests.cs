using System.Text.Json;
using NUnit.Framework;

namespace VetApp.Tests.Unit.Offline;

/// <summary>
/// Testes unitários em NUnit validando os pré-requisitos técnicos de instalação PWA
/// para Android (Chrome) e iOS (Safari) no cliente Blazor WebAssembly.
/// </summary>
[TestFixture]
public sealed class PwaManifestEMetaTagsNUnitTests
{
    /// <summary>
    /// Garante que o manifesto PWA possui nome, modo standalone e ícones 192x192 e 512x512 presentes em disco.
    /// </summary>
    [Test]
    public void ManifestWebmanifest_DeveAtenderCriteriosDeInstalacaoPwa()
    {
        var wwwroot = ObterDiretorioWwwroot();
        var manifestPath = Path.Combine(wwwroot, "manifest.webmanifest");

        Assert.That(File.Exists(manifestPath), Is.True, "manifest.webmanifest não encontrado.");

        using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var root = doc.RootElement;

        Assert.That(root.GetProperty("name").GetString(), Is.EqualTo("VetPorte"));
        Assert.That(root.GetProperty("short_name").GetString(), Is.EqualTo("VetPorte"));
        Assert.That(root.GetProperty("display").GetString(), Is.EqualTo("standalone"));

        var icons = root.GetProperty("icons").EnumerateArray().ToList();
        Assert.That(icons.Any(i => i.GetProperty("sizes").GetString() == "192x192"), Is.True);
        Assert.That(icons.Any(i => i.GetProperty("sizes").GetString() == "512x512"), Is.True);

        foreach (var icon in icons)
        {
            var src = icon.GetProperty("src").GetString();
            Assert.That(string.IsNullOrWhiteSpace(src), Is.False);
            Assert.That(File.Exists(Path.Combine(wwwroot, src!)), Is.True, $"Ícone PWA '{src}' não encontrado em wwwroot.");
        }
    }

    /// <summary>
    /// Garante que <c>index.html</c> contém as meta tags e vínculos necessários para instalação no Android Chrome e iOS Safari.
    /// </summary>
    [Test]
    public void IndexHtml_DeveConterMetaTagsPwaParaAndroidEIosEServiceWorker()
    {
        var wwwroot = ObterDiretorioWwwroot();
        var indexHtml = File.ReadAllText(Path.Combine(wwwroot, "index.html"));

        Assert.That(indexHtml, Does.Contain("manifest.webmanifest"));
        Assert.That(indexHtml, Does.Contain("apple-touch-icon"));
        Assert.That(indexHtml, Does.Contain("apple-mobile-web-app-capable"));
        Assert.That(indexHtml, Does.Contain("apple-mobile-web-app-title"));
        Assert.That(indexHtml, Does.Contain("mobile-web-app-capable"));
        Assert.That(indexHtml, Does.Contain("theme-color"));
        Assert.That(indexHtml, Does.Contain("navigator.serviceWorker.register('service-worker.js'"));
        Assert.That(File.Exists(Path.Combine(wwwroot, "service-worker.published.js")), Is.True);
    }

    private static string ObterDiretorioWwwroot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VetApp.sln")))
        {
            dir = dir.Parent;
        }

        Assert.That(dir, Is.Not.Null, "Raiz da solução VetApp.sln não encontrada.");
        return Path.Combine(dir!.FullName, "src", "VetApp.Client", "wwwroot");
    }
}
