namespace VetApp.Shared.Contracts.AtendimentoClinico;

/// <summary>
/// Classificação do temperamento observado durante a avaliação geral do animal.
/// </summary>
public enum Temperamento
{
    /// <summary>
    /// Animal calmo, cooperativo e de fácil manejo.
    /// </summary>
    Docil = 1,

    /// <summary>
    /// Animal reativo ou hostil, exigindo maior cautela na contenção.
    /// </summary>
    Agressivo = 2,

    /// <summary>
    /// Animal assustado, tenso ou arisco durante o exame.
    /// </summary>
    Inseguro = 3
}

/// <summary>
/// Nível de consciência observado na avaliação clínica inicial do animal.
/// </summary>
public enum NivelConsciencia
{
    /// <summary>
    /// Animal prostrado ou com resposta reduzida a estímulos.
    /// </summary>
    Apatico = 1,

    /// <summary>
    /// Animal atento e responsivo normalmente ao ambiente.
    /// </summary>
    Alerta = 2,

    /// <summary>
    /// Animal hiper-reativo, agitado ou inquieto.
    /// </summary>
    Excitado = 3,

    /// <summary>
    /// Animal inconsciente e sem resposta a estímulos externos.
    /// </summary>
    Coma = 4
}

/// <summary>
/// Postura corporal apresentada pelo animal durante a avaliação geral.
/// </summary>
public enum Postura
{
    /// <summary>
    /// Animal em estação normal apoiado sobre os quatro membros.
    /// </summary>
    Quadrupedal = 1,

    /// <summary>
    /// Animal deitado (decúbito esternal ou lateral).
    /// </summary>
    Decubito = 2,

    /// <summary>
    /// Animal apresentando postura atípica, antálgica ou com alterações posturais.
    /// </summary>
    Anormal = 3
}

/// <summary>
/// Classificação do escore corporal / estado nutricional do animal.
/// </summary>
public enum EstadoNutricional
{
    /// <summary>
    /// Animal extremamente debilitado, com perda severa de massa muscular e gordura.
    /// </summary>
    Caquetico = 1,

    /// <summary>
    /// Animal abaixo do peso ideal, com reservas corporais reduzidas.
    /// </summary>
    Magro = 2,

    /// <summary>
    /// Animal com condição corporal adequada para a espécie.
    /// </summary>
    Regular = 3,

    /// <summary>
    /// Animal com sobrepeso ou acúmulo excessivo de gordura corporal.
    /// </summary>
    Gordo = 4
}

/// <summary>
/// Classificação clínica da frequência cardíaca aferida em batimentos por minuto (bpm).
/// </summary>
public enum ClassificacaoFrequenciaCardiaca
{
    /// <summary>
    /// Frequência cardíaca abaixo do intervalo fisiológico esperado.
    /// </summary>
    Bradicardia = 1,

    /// <summary>
    /// Frequência cardíaca dentro do intervalo fisiológico normal.
    /// </summary>
    Normocardia = 2,

    /// <summary>
    /// Frequência cardíaca acima do intervalo fisiológico esperado.
    /// </summary>
    Taquicardia = 3
}

/// <summary>
/// Classificação clínica da frequência respiratória aferida em movimentos por minuto (mpm).
/// </summary>
public enum ClassificacaoFrequenciaRespiratoria
{
    /// <summary>
    /// Frequência respiratória abaixo do intervalo fisiológico esperado.
    /// </summary>
    Bradipneia = 1,

    /// <summary>
    /// Frequência respiratória dentro do intervalo fisiológico normal.
    /// </summary>
    Normopneia = 2,

    /// <summary>
    /// Frequência respiratória acima do intervalo fisiológico esperado.
    /// </summary>
    Taquipneia = 3
}

/// <summary>
/// Classificação clínica da temperatura retal/corporal aferida em graus Celsius.
/// </summary>
public enum ClassificacaoTemperatura
{
    /// <summary>
    /// Temperatura corporal abaixo do intervalo fisiológico esperado.
    /// </summary>
    Hipotermia = 1,

    /// <summary>
    /// Temperatura corporal dentro do intervalo fisiológico normal.
    /// </summary>
    Normotermia = 2,

    /// <summary>
    /// Temperatura corporal acima do intervalo fisiológico esperado.
    /// </summary>
    Hipertermia = 3
}

/// <summary>
/// Sistemas corporais avaliados no exame físico específico de grandes animais.
/// </summary>
public enum SistemaCorporal
{
    /// <summary>
    /// Sistema respiratório (vias aéreas superiores, pulmões e padrão respiratório).
    /// </summary>
    Respiratorio = 1,

    /// <summary>
    /// Sistema cardiovascular (coração, bulhas e circulação periférica).
    /// </summary>
    Cardiaco = 2,

    /// <summary>
    /// Sistema digestório (cavidade oral, rúmen/abdômen, motilidade e fezes).
    /// </summary>
    Digestorio = 3,

    /// <summary>
    /// Sistema gênito-urinário (rins, bexiga, trato reprodutivo e glândula mamária).
    /// </summary>
    GenitoUrinario = 4,

    /// <summary>
    /// Sistema locomotor (cascos, membros, articulações e marcha).
    /// </summary>
    Locomotor = 5,

    /// <summary>
    /// Sistema neurológico (reflexos, pares cranianos, coordenação e propriocepção).
    /// </summary>
    Neurologico = 6,

    /// <summary>
    /// Sistema reprodutor (órgãos genitais externos/internos, útero, ovários, testículos e glândula mamária).
    /// </summary>
    Reprodutor = 7
}
