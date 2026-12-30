using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Animais.Data;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Validation;

/// <summary>
/// Validador interno compartilhado entre <c>AnimaisService</c> e <c>AnimaisModuleApi</c> para garantir
/// isolamento multi-tenant de ancestrais e ausência de ciclos diretos ou indiretos na árvore genealógica.
/// </summary>
internal static class GenealogiaValidator
{
    /// <summary>
    /// Valida se <paramref name="paiId"/> e <paramref name="maeId"/> existem, estão ativos, pertencem ao mesmo
    /// proprietário de <paramref name="animalId"/> e não introduzem ciclos diretos ou indiretos na árvore genealógica.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core do módulo <c>Animais</c>.</param>
    /// <param name="animalId">Identificador do animal filho.</param>
    /// <param name="proprietarioId">Identificador do proprietário do animal filho.</param>
    /// <param name="paiId">Identificador opcional do pai.</param>
    /// <param name="maeId">Identificador opcional da mãe.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, erro tipado de validação ou não encontrado.</returns>
    public static async Task<Result> ValidarAncestraisSemCicloAsync(
        AnimaisDbContext dbContext,
        Guid animalId,
        Guid proprietarioId,
        Guid? paiId,
        Guid? maeId,
        CancellationToken cancellationToken)
    {
        if (paiId.HasValue && paiId.Value == animalId)
        {
            return Result.Failure(Error.Validation("Animais.CicloGenealogico", "Um animal não pode ser pai de si mesmo."));
        }

        if (maeId.HasValue && maeId.Value == animalId)
        {
            return Result.Failure(Error.Validation("Animais.CicloGenealogico", "Um animal não pode ser mãe de si mesmo."));
        }

        if (paiId.HasValue && maeId.HasValue && paiId.Value == maeId.Value)
        {
            return Result.Failure(Error.Validation("Animais.PaiIgualAMae", "O pai e a mãe do animal não podem ser o mesmo registro."));
        }

        if (!paiId.HasValue && !maeId.HasValue)
        {
            return Result.Success();
        }

        if (paiId.HasValue)
        {
            var pai = await dbContext.Animais
                .AsNoTracking()
                .Where(a => a.Id == paiId.Value && a.Ativo)
                .Select(a => new { a.Id, a.ProprietarioId })
                .FirstOrDefaultAsync(cancellationToken);

            if (pai is null)
            {
                return Result.Failure(Error.NotFound("Animais.PaiNaoEncontrado", "O animal informado como pai não foi encontrado."));
            }

            if (pai.ProprietarioId != proprietarioId)
            {
                return Result.Failure(Error.Validation(
                    "Animais.AncestralDeOutroProprietario",
                    "O animal informado como pai pertence a outro proprietário. Para ancestrais externos, informe o nome do pai externo."));
            }
        }

        if (maeId.HasValue)
        {
            var mae = await dbContext.Animais
                .AsNoTracking()
                .Where(a => a.Id == maeId.Value && a.Ativo)
                .Select(a => new { a.Id, a.ProprietarioId })
                .FirstOrDefaultAsync(cancellationToken);

            if (mae is null)
            {
                return Result.Failure(Error.NotFound("Animais.MaeNaoEncontrada", "O animal informado como mãe não foi encontrado."));
            }

            if (mae.ProprietarioId != proprietarioId)
            {
                return Result.Failure(Error.Validation(
                    "Animais.AncestralDeOutroProprietario",
                    "O animal informado como mãe pertence a outro proprietário. Para ancestrais externos, informe o nome da mãe externa."));
            }
        }

        // Busca em largura nos ancestrais de PaiId e MaeId (incluindo ancestrais inativados historicamente)
        // para impedir qualquer ciclo indireto em múltiplas gerações (ex.: avô -> neto).
        var fila = new Queue<Guid>();
        var visitados = new HashSet<Guid>();
        if (paiId.HasValue) fila.Enqueue(paiId.Value);
        if (maeId.HasValue) fila.Enqueue(maeId.Value);

        var passos = 0;
        const int maxPassos = 128;

        while (fila.Count > 0 && passos < maxPassos)
        {
            var loteIds = new List<Guid>();
            while (fila.Count > 0 && loteIds.Count < 16)
            {
                var atual = fila.Dequeue();
                if (visitados.Add(atual))
                {
                    loteIds.Add(atual);
                }
            }

            if (loteIds.Count == 0)
            {
                break;
            }

            passos++;
            var pais = await dbContext.Animais
                .AsNoTracking()
                .Where(a => loteIds.Contains(a.Id) && a.ProprietarioId == proprietarioId)
                .Select(a => new { a.PaiId, a.MaeId })
                .ToListAsync(cancellationToken);

            foreach (var p in pais)
            {
                if (p.PaiId == animalId || p.MaeId == animalId)
                {
                    return Result.Failure(Error.Validation(
                        "Animais.CicloGenealogico",
                        "A relação genealógica informada forma um ciclo inválido na árvore de ancestrais."));
                }

                if (p.PaiId.HasValue && !visitados.Contains(p.PaiId.Value))
                {
                    fila.Enqueue(p.PaiId.Value);
                }

                if (p.MaeId.HasValue && !visitados.Contains(p.MaeId.Value))
                {
                    fila.Enqueue(p.MaeId.Value);
                }
            }
        }

        return Result.Success();
    }
}
