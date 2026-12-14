using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Comun;
using CorteLimpio.Domain.Conversacion;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class ConversacionesEnMemoria(CotizacionesEnMemoria cotizaciones) : IConversacionRepository
{
    private readonly Dictionary<(string, string), List<Turno>> _turnos = [];
    private readonly Lock _candado = new();

    public bool Conflicto { get; set; }

    public IReadOnlyList<Turno> De(string usuario, string cotizacionId)
    {
        lock (_candado)
        {
            return [.. _turnos.GetValueOrDefault((usuario, cotizacionId)) ?? []];
        }
    }

    public Task<IReadOnlyList<Turno>> ListarAsync(string propietarioId, string cotizacionId, CancellationToken cancellationToken) =>
        Task.FromResult(De(propietarioId, cotizacionId));

    public async Task CrearAsync(Cotizacion cotizacion, Turno primero, CancellationToken cancellationToken)
    {
        await cotizaciones.AgregarAsync(cotizacion, cancellationToken);
        lock (_candado)
        {
            _turnos[(cotizacion.PropietarioId, cotizacion.Id)] = [primero];
        }
    }

    public async Task<bool> GuardarTurnoAsync(
        Cotizacion cotizacion,
        Turno turno,
        int turnosLeidos,
        bool partidasCambiadas,
        CancellationToken cancellationToken)
    {
        lock (_candado)
        {
            var clave = (cotizacion.PropietarioId, cotizacion.Id);
            var lista = _turnos.TryGetValue(clave, out var existentes) ? existentes : _turnos[clave] = [];
            if (Conflicto || lista.Any(t => t.Numero == turno.Numero))
            {
                return false;
            }

            lista.Add(turno);
        }

        await cotizaciones.ActualizarAsync(cotizacion, cancellationToken);
        return true;
    }
}

public sealed class CargasEnMemoria : IAlmacenCargas, IRegistroCargas
{
    private readonly Dictionary<(string, string), ImagenCargada> _objetos = [];
    private readonly HashSet<(string, string)> _usadas = [];

    public List<string> Borradas { get; } = [];

    public void Subir(string usuario, string id, string tipo, byte[] datos) => _objetos[(usuario, id)] = new ImagenCargada(tipo, datos);

    public bool Existe(string usuario, string id) => _objetos.ContainsKey((usuario, id));

    public Task<CargaFirmada> FirmarAsync(string propietarioId, string idCarga, FormatoImagen formato, long bytes, CancellationToken cancellationToken) =>
        Task.FromResult(new CargaFirmada(
            "https://cargas-prueba.s3.us-east-2.amazonaws.com/",
            new Dictionary<string, string>
            {
                ["key"] = $"cargas/{propietarioId}/{idCarga}",
                ["Content-Type"] = formato.TipoContenido()
            },
            new DateTimeOffset(2026, 12, 14, 10, 15, 0, TimeSpan.Zero)));

    public Task<ImagenCargada?> LeerAsync(string propietarioId, string idCarga, CancellationToken cancellationToken) =>
        Task.FromResult(_objetos.GetValueOrDefault((propietarioId, idCarga)));

    public Task BorrarAsync(string propietarioId, string idCarga, CancellationToken cancellationToken)
    {
        Borradas.Add(idCarga);
        _objetos.Remove((propietarioId, idCarga));
        return Task.CompletedTask;
    }

    public Task<bool> MarcarUsadaAsync(string propietarioId, string idCarga, CancellationToken cancellationToken) =>
        Task.FromResult(_usadas.Add((propietarioId, idCarga)));
}

public sealed class CopilotoConversacionProgramable : ICopilotoConversacion
{
    public Func<ContextoTurno, Result<SalidaTurno>> Responder { get; set; } = contexto =>
        new SalidaTurno("Listo.", new CambiosCotizacion([], [], []), 100, 20);

    public int Invocaciones { get; private set; }

    public ContextoTurno? Ultimo { get; private set; }

    public Task<Result<SalidaTurno>> ContinuarAsync(ContextoTurno contexto, CancellationToken cancellationToken)
    {
        Invocaciones++;
        Ultimo = contexto;
        return Task.FromResult(Responder(contexto));
    }
}
