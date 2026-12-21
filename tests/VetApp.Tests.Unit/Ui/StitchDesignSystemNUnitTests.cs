using System.Text.Json;
using NUnit.Framework;

namespace VetApp.Tests.Unit.Ui;

/// <summary>
/// Testes unitários em NUnit validando a presença dos ativos visuais, tokens do design system
/// "VetApp Field Clinical" e estrutura das telas implementadas a partir do Stitch.
/// </summary>
[TestFixture]
public sealed class StitchDesignSystemNUnitTests
{
    /// <summary>
    /// Garante que o logotipo do VetApp está disponível em <c>wwwroot/images/logo.jpg</c>
    /// e que a cor de tema PWA usa o verde floresta primário (<c>#004328</c>).
    /// </summary>
    [Test]
    public void AtivosETemaPwa_DevemRefletirDesignSystemVetAppFieldClinical()
    {
        var wwwroot = ObterDiretorioClient("wwwroot");

        Assert.That(File.Exists(Path.Combine(wwwroot, "images", "logo.jpg")), Is.True,
            "Logotipo wwwroot/images/logo.jpg não encontrado.");

        var indexHtml = File.ReadAllText(Path.Combine(wwwroot, "index.html"));
        Assert.That(indexHtml, Does.Contain("#004328"));
        Assert.That(indexHtml, Does.Contain("Red+Hat+Display"));
        Assert.That(indexHtml, Does.Contain("Instrument+Sans"));
        Assert.That(indexHtml, Does.Contain("Red+Hat+Mono"));
        Assert.That(indexHtml, Does.Contain("Material+Symbols+Outlined"));

        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(wwwroot, "manifest.webmanifest")));
        Assert.That(doc.RootElement.GetProperty("theme_color").GetString(), Is.EqualTo("#004328"));
    }

    /// <summary>
    /// Garante que <c>wwwroot/css/app.css</c> define os tokens principais de cor, tipografia e superfície do design system.
    /// </summary>
    [Test]
    public void AppCss_DeveDefinirTokensVetAppFieldClinical()
    {
        var appCss = File.ReadAllText(Path.Combine(ObterDiretorioClient("wwwroot", "css"), "app.css"));

        Assert.That(appCss, Does.Contain("--vet-primary: #004328"));
        Assert.That(appCss, Does.Contain("--vet-secondary: #425F8B"));
        Assert.That(appCss, Does.Contain("--vet-surface: #F7FAF5"));
        Assert.That(appCss, Does.Contain("--vet-success-container: #C0FFD8"));
        Assert.That(appCss, Does.Contain("--vet-warning-container: #FEF3C7"));
        Assert.That(appCss, Does.Contain("--vet-info-container: #D5E3FF"));
        Assert.That(appCss, Does.Contain("--rz-primary: #004328"));
    }

    /// <summary>
    /// Garante que a tela de login utiliza o layout dedicado de autenticação (<c>AuthLayout</c>) com o logotipo e nota offline.
    /// </summary>
    [Test]
    public void LoginRazor_DeveUsarAuthLayoutELogoVetApp()
    {
        var clientRoot = ObterDiretorioClient();
        Assert.That(File.Exists(Path.Combine(clientRoot, "Layout", "AuthLayout.razor")), Is.True,
            "Layout/AuthLayout.razor não encontrado.");

        var loginRazor = File.ReadAllText(Path.Combine(clientRoot, "Pages", "Login.razor"));
        Assert.That(loginRazor, Does.Contain("@layout AuthLayout"));
        Assert.That(loginRazor, Does.Contain("images/logo.jpg"));
        Assert.That(loginRazor, Does.Contain("Acessar VetPorte"));
    }

    private static string ObterDiretorioClient(params string[] segmentos)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VetApp.sln")))
        {
            dir = dir.Parent;
        }

        Assert.That(dir, Is.Not.Null, "Raiz da solução VetApp.sln não encontrada.");
        return Path.Combine([dir!.FullName, "src", "VetApp.Client", .. segmentos]);
    }
}
