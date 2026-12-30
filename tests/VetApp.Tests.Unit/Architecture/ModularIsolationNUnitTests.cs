using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace VetApp.Tests.Unit.Architecture;

/// <summary>
/// Testes de auditoria arquitetural em NUnit que validam o isolamento estrito entre os 9 módulos
/// do monólito modular e a conformidade de segurança de variáveis de ambiente (<c>.env</c> e <c>.env.example</c>).
/// </summary>
[TestFixture]
public sealed class ModularIsolationNUnitTests
{
    private static readonly string[] ModulosEsperados =
    [
        "VetApp.Modules.Identidade",
        "VetApp.Modules.Acesso",
        "VetApp.Modules.Animais",
        "VetApp.Modules.Vacinacao",
        "VetApp.Modules.AtendimentoClinico",
        "VetApp.Modules.Manejo",
        "VetApp.Modules.Reproducao",
        "VetApp.Modules.Financeiro",
        "VetApp.Modules.Agenda"
    ];

    private static readonly string[] DbContextsConhecidos =
    [
        "VetAppIdentityDbContext",
        "AcessoDbContext",
        "AnimaisDbContext",
        "VacinacaoDbContext",
        "AtendimentoClinicoDbContext",
        "ManejoDbContext",
        "ReproducaoDbContext",
        "FinanceiroDbContext",
        "AgendaDbContext"
    ];

    private static readonly string[] VariaveisObrigatoriasEnvExample =
    [
        "SQLSERVER_SA_PASSWORD=",
        "SQLSERVER_PORT=",
        "SQLSERVER_DATABASE=",
        "DB_CONNECTION_STRING=",
        "JWT_SECRET_KEY=",
        "JWT_ISSUER=",
        "JWT_AUDIENCE=",
        "JWT_EXPIRATION_MINUTES=",
        "CORS_ALLOWED_ORIGINS=",
        "MINIO_ENDPOINT=",
        "MINIO_ACCESS_KEY=",
        "MINIO_SECRET_KEY=",
        "MINIO_BUCKET_NAME=",
        "MINIO_USE_SSL=",
        "GOOGLE_OAUTH_CLIENT_ID=",
        "GOOGLE_OAUTH_CLIENT_SECRET=",
        "GOOGLE_OAUTH_REDIRECT_URI=",
        "GOOGLE_TOKEN_ENCRYPTION_KEY="
    ];

    /// <summary>
    /// Garante que todos os 9 módulos esperados existem em <c>src/Modules/</c> e que nenhum <c>.csproj</c>
    /// referencia outro módulo (<c>VetApp.Modules.*</c>), comunicando-se exclusivamente via <c>VetApp.Shared</c>.
    /// </summary>
    [Test]
    public void ProjetosDosModulos_NaoDevemReferenciarOutrosModulos()
    {
        var raiz = ObterRaizRepositorio();
        var diretorioModulos = Path.Combine(raiz, "src", "Modules");

        var diretoriosEncontrados = Directory
            .GetDirectories(diretorioModulos, "VetApp.Modules.*")
            .Select(Path.GetFileName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.That(
            diretoriosEncontrados,
            Is.EquivalentTo(ModulosEsperados),
            "O conjunto de módulos em src/Modules deve corresponder exatamente aos 9 módulos previstos na arquitetura.");

        foreach (var modulo in ModulosEsperados)
        {
            var caminhoCsproj = Path.Combine(diretorioModulos, modulo, $"{modulo}.csproj");
            Assert.That(File.Exists(caminhoCsproj), Is.True, $"Arquivo de projeto não encontrado: '{caminhoCsproj}'.");

            var documento = XDocument.Load(caminhoCsproj);
            var referenciasProjeto = documento
                .Descendants("ProjectReference")
                .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                .ToList();

            foreach (var referencia in referenciasProjeto)
            {
                Assert.That(
                    referencia,
                    Does.Not.Contain("VetApp.Modules."),
                    $"O módulo '{modulo}' não pode referenciar diretamente outro módulo ('{referencia}').");

                Assert.That(
                    referencia,
                    Does.Contain("VetApp.Shared.csproj"),
                    $"O módulo '{modulo}' deve referenciar apenas 'VetApp.Shared.csproj' como ProjectReference, encontrado: '{referencia}'.");
            }
        }
    }

    /// <summary>
    /// Garante que nenhum arquivo C# dentro de um módulo importa namespaces ou referencia <c>DbContext</c>
    /// pertencente a outro módulo do monólito.
    /// </summary>
    [Test]
    public void CodigoDosModulos_NaoDeveReferenciarDbContextOuNamespaceDeOutroModulo()
    {
        var raiz = ObterRaizRepositorio();
        var diretorioModulos = Path.Combine(raiz, "src", "Modules");

        foreach (var moduloAtual in ModulosEsperados)
        {
            var pastaModulo = Path.Combine(diretorioModulos, moduloAtual);
            var outrosModulos = ModulosEsperados.Where(m => !string.Equals(m, moduloAtual, StringComparison.Ordinal)).ToArray();

            var arquivosCs = Directory
                .GetFiles(pastaModulo, "*.cs", SearchOption.AllDirectories)
                .Where(c => !c.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                         && !c.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

            foreach (var arquivo in arquivosCs)
            {
                var conteudo = File.ReadAllText(arquivo);
                var caminhoRelativo = Path.GetRelativePath(raiz, arquivo);

                foreach (var outroModulo in outrosModulos)
                {
                    Assert.That(
                        Regex.IsMatch(conteudo, $@"\b{Regex.Escape(outroModulo)}\b"),
                        Is.False,
                        $"O arquivo '{caminhoRelativo}' do módulo '{moduloAtual}' referencia o módulo '{outroModulo}'.");
                }

                // Verifica também se nenhum DbContext de outro módulo é mencionado no código do módulo atual.
                var sufixoAtual = moduloAtual["VetApp.Modules.".Length..];
                var dbContextProprio = sufixoAtual == "Identidade"
                    ? "VetAppIdentityDbContext"
                    : $"{sufixoAtual}DbContext";

                foreach (var outroDbContext in DbContextsConhecidos.Where(d => d != dbContextProprio))
                {
                    Assert.That(
                        Regex.IsMatch(conteudo, $@"\b{Regex.Escape(outroDbContext)}\b"),
                        Is.False,
                        $"O arquivo '{caminhoRelativo}' do módulo '{moduloAtual}' referencia o DbContext '{outroDbContext}' de outro módulo.");
                }
            }
        }
    }

    /// <summary>
    /// Garante que o arquivo <c>.env.example</c> documenta todas as variáveis obrigatórias (incluindo MinIO e Google Calendar OAuth)
    /// e que o <c>.gitignore</c> protege o arquivo <c>.env</c> contra versionamento acidental.
    /// </summary>
    [Test]
    public void ConfiguracaoAmbiente_DeveDocumentarVariaveisNoEnvExampleEIgnorarEnvNoGitIgnore()
    {
        var raiz = ObterRaizRepositorio();
        var caminhoEnvExample = Path.Combine(raiz, ".env.example");
        var caminhoGitIgnore = Path.Combine(raiz, ".gitignore");

        Assert.That(File.Exists(caminhoEnvExample), Is.True, "Arquivo '.env.example' não encontrado na raiz do repositório.");
        Assert.That(File.Exists(caminhoGitIgnore), Is.True, "Arquivo '.gitignore' não encontrado na raiz do repositório.");

        var envExample = File.ReadAllText(caminhoEnvExample);
        foreach (var variavel in VariaveisObrigatoriasEnvExample)
        {
            Assert.That(
                envExample,
                Does.Contain(variavel),
                $"A variável obrigatória '{variavel}' deve estar documentada em '.env.example'.");
        }

        var linhasGitIgnore = File.ReadAllLines(caminhoGitIgnore).Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal);
        Assert.That(
            linhasGitIgnore.Contains(".env"),
            Is.True,
            "O arquivo '.gitignore' deve conter a entrada '.env' para impedir versionamento de segredos.");
    }

    /// <summary>
    /// Garante que nenhum arquivo <c>appsettings*.json</c> sob <c>src/</c> contenha credenciais,
    /// strings de conexão do SQL Server ou chaves secretas hardcoded fora do <c>.env</c>.
    /// </summary>
    [Test]
    public void ArquivosAppSettings_NaoDevemConterSegredosOuConnectionStrings()
    {
        var raiz = ObterRaizRepositorio();
        var pastaSrc = Path.Combine(raiz, "src");

        string[] padroesProibidos =
        [
            "ConnectionStrings",
            "DB_CONNECTION_STRING",
            "JWT_SECRET_KEY",
            "MINIO_SECRET_KEY",
            "GOOGLE_OAUTH_CLIENT_SECRET",
            "GOOGLE_TOKEN_ENCRYPTION_KEY",
            "Password="
        ];

        var arquivosAppSettings = Directory
            .GetFiles(pastaSrc, "appsettings*.json", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToArray();

        Assert.That(arquivosAppSettings, Is.Not.Empty, "Esperava-se localizar arquivos appsettings*.json em src/.");

        foreach (var arquivo in arquivosAppSettings)
        {
            var conteudo = File.ReadAllText(arquivo);
            var caminhoRelativo = Path.GetRelativePath(raiz, arquivo);

            foreach (var padrao in padroesProibidos)
            {
                Assert.That(
                    conteudo,
                    Does.Not.Contain(padrao).IgnoreCase,
                    $"O arquivo '{caminhoRelativo}' não pode conter segredos ou connection strings ('{padrao}'). Use exclusivamente '.env'.");
            }
        }
    }

    private static string ObterRaizRepositorio()
    {
        var atual = new DirectoryInfo(AppContext.BaseDirectory);

        while (atual is not null && !File.Exists(Path.Combine(atual.FullName, "VetApp.sln")))
        {
            atual = atual.Parent;
        }

        Assert.That(atual, Is.Not.Null, "Não foi possível localizar a raiz do repositório contendo 'VetApp.sln'.");

        return atual!.FullName;
    }
}
