using NUnit.Framework;

namespace VetApp.Tests.Unit.Documentation;

/// <summary>
/// Testes unitários em NUnit que validam a existência e a estrutura mínima dos ADRs em <c>docs/adr/</c>.
/// </summary>
[TestFixture]
public sealed class AdrDocumentationNUnitTests
{
    private static readonly string[] ArquivosAdrObrigatorios =
    [
        "template.md",
        "0001-monolito-modular-com-di-padrao.md",
        "0002-autenticacao-identity-jwt.md",
        "0003-estrategia-offline-localstorage-sqlite.md",
        "0004-padrao-result-t-e-tdd.md",
        "0005-isolamento-fisico-modulos-e-identidade.md",
        "0006-contratos-intermodulos-e-regras-sanitarias.md",
        "0007-modulo-acesso-convites-e-permissoes.md",
        "0008-modulo-atendimento-clinico-ficha-digital.md",
        "0009-pwa-sqlite-wasm-e-exportacao-pdf-questpdf.md",
        "0010-cadastro-animal-pelo-veterinario-e-proprietario-pendente.md",
        "0011-evolucao-modulo-acesso-permissoes-e-solicitacoes.md",
        "0012-storage-minio-assinatura-visual-e-documentos-pdf.md",
        "0013-modulo-manejo-lotes-e-curva-gmd.md",
        "0014-catalogo-hibrido-principios-ativos-antiparasitarios.md",
        "0015-modulo-reproducao-pedigree-e-rastreabilidade.md",
        "0016-modulo-financeiro-e-resumo-visita-pix.md",
        "0017-modulo-agenda-google-calendar-oauth-e-ics.md",
        "0018-periodo-de-teste-14-dias-identidade.md"
    ];

    private static readonly string[] SecoesObrigatorias =
    [
        "## Status",
        "## Data",
        "## Contexto",
        "## Decisão",
        "## Consequências"
    ];

    /// <summary>
    /// Garante que o índice <c>docs/adr/README.md</c> existe e referencia o template e todos os ADRs iniciais.
    /// </summary>
    [Test]
    public void IndiceAdr_DeveExistirEReferenciarTodosOsArquivosObrigatorios()
    {
        var diretorioAdr = ObterDiretorioAdr();
        var caminhoIndice = Path.Combine(diretorioAdr, "README.md");

        Assert.That(File.Exists(caminhoIndice), Is.True, $"Arquivo de índice não encontrado em '{caminhoIndice}'.");

        var conteudo = File.ReadAllText(caminhoIndice);

        foreach (var arquivo in ArquivosAdrObrigatorios)
        {
            Assert.That(
                conteudo,
                Does.Contain(arquivo),
                $"O índice 'docs/adr/README.md' deve referenciar '{arquivo}'.");
        }

        // Garante que nenhum arquivo Markdown criado em docs/adr/ fique fora do índice README.md.
        var todosArquivosMd = Directory
            .GetFiles(diretorioAdr, "*.md", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .Where(n => !string.Equals(n, "README.md", StringComparison.OrdinalIgnoreCase));

        foreach (var arquivoMd in todosArquivosMd)
        {
            Assert.That(
                conteudo,
                Does.Contain(arquivoMd!),
                $"O arquivo '{arquivoMd}' existe em 'docs/adr/' mas não está listado em 'docs/adr/README.md'.");
        }
    }

    /// <summary>
    /// Garante que o template e cada ADR inicial existem e contêm título H1 e todas as seções obrigatórias.
    /// </summary>
    /// <param name="nomeArquivo">Nome do arquivo Markdown esperado em <c>docs/adr/</c>.</param>
    [TestCase("template.md")]
    [TestCase("0001-monolito-modular-com-di-padrao.md")]
    [TestCase("0002-autenticacao-identity-jwt.md")]
    [TestCase("0003-estrategia-offline-localstorage-sqlite.md")]
    [TestCase("0004-padrao-result-t-e-tdd.md")]
    [TestCase("0005-isolamento-fisico-modulos-e-identidade.md")]
    [TestCase("0006-contratos-intermodulos-e-regras-sanitarias.md")]
    [TestCase("0007-modulo-acesso-convites-e-permissoes.md")]
    [TestCase("0008-modulo-atendimento-clinico-ficha-digital.md")]
    [TestCase("0009-pwa-sqlite-wasm-e-exportacao-pdf-questpdf.md")]
    [TestCase("0010-cadastro-animal-pelo-veterinario-e-proprietario-pendente.md")]
    [TestCase("0011-evolucao-modulo-acesso-permissoes-e-solicitacoes.md")]
    [TestCase("0012-storage-minio-assinatura-visual-e-documentos-pdf.md")]
    [TestCase("0013-modulo-manejo-lotes-e-curva-gmd.md")]
    [TestCase("0014-catalogo-hibrido-principios-ativos-antiparasitarios.md")]
    [TestCase("0015-modulo-reproducao-pedigree-e-rastreabilidade.md")]
    [TestCase("0016-modulo-financeiro-e-resumo-visita-pix.md")]
    [TestCase("0017-modulo-agenda-google-calendar-oauth-e-ics.md")]
    [TestCase("0018-periodo-de-teste-14-dias-identidade.md")]
    public void DocumentoAdr_DeveExistirEConterSecoesObrigatorias(string nomeArquivo)
    {
        var diretorioAdr = ObterDiretorioAdr();
        var caminhoArquivo = Path.Combine(diretorioAdr, nomeArquivo);

        Assert.That(File.Exists(caminhoArquivo), Is.True, $"Documento ADR não encontrado em '{caminhoArquivo}'.");

        var conteudo = File.ReadAllText(caminhoArquivo);
        var primeiraLinhaNaoVazia = conteudo
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? string.Empty;

        Assert.That(
            primeiraLinhaNaoVazia,
            Does.StartWith("# "),
            $"O documento '{nomeArquivo}' deve iniciar com um título Markdown H1 ('# ...').");

        foreach (var secao in SecoesObrigatorias)
        {
            Assert.That(
                conteudo,
                Does.Contain(secao),
                $"O documento '{nomeArquivo}' deve conter a seção obrigatória '{secao}'.");
        }
    }

    private static string ObterDiretorioAdr()
    {
        // Percorre os diretórios ancestrais a partir do diretório de execução até localizar VetApp.sln.
        var atual = new DirectoryInfo(AppContext.BaseDirectory);

        while (atual is not null && !File.Exists(Path.Combine(atual.FullName, "VetApp.sln")))
        {
            atual = atual.Parent;
        }

        Assert.That(atual, Is.Not.Null, "Não foi possível localizar a raiz do repositório contendo 'VetApp.sln'.");

        return Path.Combine(atual!.FullName, "docs", "adr");
    }
}
