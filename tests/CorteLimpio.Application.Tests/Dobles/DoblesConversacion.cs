using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Application.Catalogo.Personal;
using CorteLimpio.Application.Conversacion;
using CorteLimpio.Application.Cotizaciones.GenerarBorrador;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Tests.Dobles;

internal sealed class ConversacionesEnMemoria(ICotizacionRepository cotizaciones) : IConversacionRepository
{
    public Dictionary<(string, string), List<Turno>> Turnos { get; } = [];

    public bool Conflicto { get; set; }

    public List<(int Leidos, bool Cambiadas)> Guardados { get; } = [];

    public int Listados { get; private set; }

    public Task<IReadOnlyList<Turno>> ListarAsync(string propietarioId, string cotizacionId, CancellationToken cancellationToken)
    {
        Listados++;
        IReadOnlyList<Turno> turnos = [.. Turnos.GetValueOrDefault((propietarioId, cotizacionId)) ?? []];
        return Task.FromResult(turnos);
    }

    public async Task CrearAsync(Cotizacion cotizacion, Turno primero, CancellationToken cancellationToken)
    {
        await cotizaciones.AgregarAsync(cotizacion, cancellationToken);
        Turnos[(cotizacion.PropietarioId, cotizacion.Id)] = [primero];
    }

    public async Task<bool> GuardarTurnoAsync(
        Cotizacion cotizacion,
        Turno turno,
        int turnosLeidos,
        bool partidasCambiadas,
        CancellationToken cancellationToken)
    {
        Guardados.Add((turnosLeidos, partidasCambiadas));
        if (Conflicto)
        {
            return false;
        }

        if (partidasCambiadas)
        {
            await cotizaciones.ActualizarAsync(cotizacion, cancellationToken);
        }

        var clave = (cotizacion.PropietarioId, cotizacion.Id);
        if (!Turnos.TryGetValue(clave, out var lista))
        {
            Turnos[clave] = lista = [];
        }

        lista.Add(turno);
        return true;
    }
}

internal sealed class AlmacenCargasFalso : IAlmacenCargas
{
    public Dictionary<(string, string), ImagenCargada> Objetos { get; } = [];

    public List<(string Usuario, string Id, FormatoImagen Formato, long Bytes)> Firmas { get; } = [];

    public List<(string Usuario, string Id)> Borrados { get; } = [];

    public Task<CargaFirmada> FirmarAsync(string propietarioId, string idCarga, FormatoImagen formato, long bytes, CancellationToken cancellationToken)
    {
        Firmas.Add((propietarioId, idCarga, formato, bytes));
        return Task.FromResult(new CargaFirmada(
            "https://cargas.example/",
            new Dictionary<string, string> { ["key"] = $"cargas/{propietarioId}/{idCarga}" },
            new DateTimeOffset(2026, 12, 14, 10, 15, 0, TimeSpan.Zero)));
    }

    public Task<ImagenCargada?> LeerAsync(string propietarioId, string idCarga, CancellationToken cancellationToken) =>
        Task.FromResult(Objetos.GetValueOrDefault((propietarioId, idCarga)));

    public Task BorrarAsync(string propietarioId, string idCarga, CancellationToken cancellationToken)
    {
        Borrados.Add((propietarioId, idCarga));
        Objetos.Remove((propietarioId, idCarga));
        return Task.CompletedTask;
    }
}

internal sealed class RegistroCargasFalso : IRegistroCargas
{
    public HashSet<(string, string)> Usadas { get; } = [];

    public Task<bool> MarcarUsadaAsync(string propietarioId, string idCarga, CancellationToken cancellationToken) =>
        Task.FromResult(Usadas.Add((propietarioId, idCarga)));
}

internal sealed class CopilotoConversacionFalso : ICopilotoConversacion
{
    public Queue<Func<ContextoTurno, Result<SalidaTurno>>> Respuestas { get; } = new();

    public List<ContextoTurno> Contextos { get; } = [];

    public void Responder(string respuesta, CambiosCotizacion cambios) =>
        Respuestas.Enqueue(_ => new SalidaTurno(respuesta, cambios, 1200, 90));

    public void Fallar(Error error) => Respuestas.Enqueue(_ => error);

    public Task<Result<SalidaTurno>> ContinuarAsync(ContextoTurno contexto, CancellationToken cancellationToken)
    {
        Contextos.Add(contexto);
        return Task.FromResult(Respuestas.Dequeue()(contexto));
    }
}

internal static class ImagenesPrueba
{
    /// <summary>PNG con firma e IHDR reales de 4 x 3 px.</summary>
    public static byte[] Png(int ancho = 4, int alto = 3)
    {
        byte[] datos = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 0, 0, 0, 0, 0, 8, 2, 0, 0, 0];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(datos.AsSpan(16), ancho);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(datos.AsSpan(20), alto);
        return datos;
    }
}

internal static class Fabrica
{
    public static GenerarBorradorHandler Borrador(
        ICopilotoCotizacion copiloto,
        ICatalogoEfectivo catalogo,
        ICotizacionRepository cotizaciones,
        IGeneradorId generador,
        IReloj reloj,
        IUsuarioActual usuario,
        IParametrosCotizacion parametros,
        ILogger<GenerarBorradorHandler>? logger = null) =>
        new(
            copiloto,
            new CopilotoConversacionFalso(),
            catalogo,
            new ConversacionesEnMemoria(cotizaciones),
            new ImagenesTurno(new AlmacenCargasFalso(), new RegistroCargasFalso()),
            generador,
            reloj,
            usuario,
            parametros,
            logger);
}
