using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using Microsoft.Extensions.Logging;

namespace CorteLimpio.Application.Tests.Catalogo.Personal;

internal sealed class CapaPersonalEnMemoria : ICatalogoPersonalRepository
{
    public Dictionary<(string Usuario, CategoriaMaterial Categoria, string Clave), RegistroPersonal> Datos { get; } = [];

    public int Escrituras { get; private set; }

    public int LotesEscritos { get; private set; }

    /// <summary>Si se define, el lote número N (1 = primero) deja sin escribir sus últimas operaciones.</summary>
    public Dictionary<int, int> NoProcesadosPorLote { get; } = [];

    public IReadOnlyList<RegistroPersonal> De(string usuario) =>
        [.. Datos.Where(d => d.Key.Usuario == usuario).Select(d => d.Value)];

    public void Sembrar(string usuario, RegistroPersonal registro) => Datos[(usuario, registro.Categoria, registro.Clave)] = registro;

    public Task<IReadOnlyList<RegistroPersonal>> ObtenerAsync(string propietarioId, CancellationToken cancellationToken) =>
        Task.FromResult(De(propietarioId));

    public Task<bool> CrearAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken)
    {
        if (Datos.ContainsKey((propietarioId, registro.Categoria, registro.Clave)))
        {
            return Task.FromResult(false);
        }

        Escrituras++;
        Sembrar(propietarioId, registro);
        return Task.FromResult(true);
    }

    public Task GuardarAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken)
    {
        Escrituras++;
        Sembrar(propietarioId, registro);
        return Task.CompletedTask;
    }

    public Task<bool> BorrarAsync(string propietarioId, CategoriaMaterial categoria, string clave, CancellationToken cancellationToken)
    {
        var borrado = Datos.Remove((propietarioId, categoria, clave));
        if (borrado)
        {
            Escrituras++;
        }

        return Task.FromResult(borrado);
    }

    public bool RechazarRenombrado { get; set; }

    public Task<bool> RenombrarAsync(string propietarioId, string claveAnterior, RegistroPersonal nuevo, CancellationToken cancellationToken)
    {
        if (RechazarRenombrado || Datos.ContainsKey((propietarioId, nuevo.Categoria, nuevo.Clave)) || !Datos.Remove((propietarioId, nuevo.Categoria, claveAnterior)))
        {
            return Task.FromResult(false);
        }

        Escrituras++;
        Sembrar(propietarioId, nuevo);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<OperacionLote>> EscribirLoteAsync(
        string propietarioId,
        IReadOnlyList<OperacionLote> operaciones,
        CancellationToken cancellationToken)
    {
        LotesEscritos++;
        var noProcesados = NoProcesadosPorLote.GetValueOrDefault(LotesEscritos);
        var escritas = operaciones.Take(operaciones.Count - noProcesados).ToList();
        foreach (var operacion in escritas)
        {
            Escrituras++;
            if (operacion.Guardar is { } registro)
            {
                Sembrar(propietarioId, registro);
            }
            else
            {
                Datos.Remove((propietarioId, operacion.Categoria, operacion.Clave));
            }
        }

        return Task.FromResult<IReadOnlyList<OperacionLote>>([.. operaciones.Skip(escritas.Count)]);
    }
}

internal sealed class LoggerCapturado<T> : ILogger<T>
{
    public List<(LogLevel Nivel, string Mensaje)> Entradas { get; } = [];

    public bool Habilitado { get; set; } = true;

    public IEnumerable<string> Mensajes => Entradas.Select(e => e.Mensaje);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => Habilitado;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Entradas.Add((logLevel, formatter(state, exception)));
}
