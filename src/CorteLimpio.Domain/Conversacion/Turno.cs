namespace CorteLimpio.Domain.Conversacion;

/// <summary>Un mensaje del usuario y la respuesta del copiloto (spec 008). Solo guarda el número de imágenes (NFR-008-06).</summary>
public sealed record Turno(
    int Numero,
    string Texto,
    int Imagenes,
    string Respuesta,
    ResumenCambios Cambios,
    DateTimeOffset CreadoEn)
{
    public int? TokensEntrada { get; init; }

    public int? TokensSalida { get; init; }
}

public static class ReglasConversacion
{
    public const int MaximoTurnos = 30;
    public const int TurnosEnContexto = 10;
    public const int MaximoImagenes = 3;
    public const int LongitudMaximaTexto = 2000;
    public const int LongitudMaximaRespuesta = 600;

    /// <summary>Número del siguiente turno; las cotizaciones anteriores a la spec 008 cuentan su descripción como turno 1.</summary>
    public static int SiguienteTurno(int turnosGuardados) => Math.Max(turnosGuardados, 1) + 1;

    public static bool EstaLlena(int turnosGuardados) => turnosGuardados >= MaximoTurnos;
}
