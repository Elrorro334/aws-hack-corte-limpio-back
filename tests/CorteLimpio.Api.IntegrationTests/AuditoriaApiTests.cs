using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

public sealed class AuditoriaApiTests : IDisposable
{
    private const string Usuario = "sub-auditoria-correo@ejemplo.com";

    private readonly FabricaApi _fabrica = new();
    private readonly ProveedorLogsMemoria _logs = new();
    private readonly WebApplicationFactory<Program> _conLogs;

    public AuditoriaApiTests() =>
        _conLogs = _fabrica.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(_logs)));

    public void Dispose()
    {
        _conLogs.Dispose();
        _fabrica.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task T_040_CrearYEditarRegistranEventosDeAuditoriaSinDatosPersonales()
    {
        using var cliente = _conLogs.CreateClient();
        cliente.DefaultRequestHeaders.Add(FabricaApi.EncabezadoUsuario, Usuario);
        cliente.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

        using var creada = await cliente.PostAsJsonAsync(
            "/v1/cotizaciones/borradores",
            new { descripcion = "Ventana en Av. Reforma 123", cliente = "Constructora Privada Norte" },
            Ct);
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var id = (string)(await creada.Content.ReadFromJsonAsync<JsonObject>(Ct))!["id"]!;

        using var editada = await cliente.PutAsJsonAsync(
            $"/v1/cotizaciones/{id}/partidas",
            new
            {
                partidas = new[]
                {
                    new { tipoPieza = "ventana_fija", anchoMm = 900, altoMm = 900, cantidad = 1, lineaAluminio = "linea_2", acabado = "natural", vidrio = "claro_6mm", notas = "nota privada" }
                }
            },
            Ct);
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);

        var auditoria = _logs.Mensajes.Where(m => m.StartsWith("Auditoría cotización:", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, auditoria.Count);
        Assert.Matches($"^Auditoría cotización: accion=crear cotizacionId={id} usuarioHash=[0-9a-f]{{64}} partidas=2 solicitudId=.+$", auditoria[0]);
        Assert.Matches($"^Auditoría cotización: accion=editar cotizacionId={id} usuarioHash=[0-9a-f]{{64}} partidas=1 solicitudId=.+$", auditoria[1]);
        Assert.DoesNotContain("sin-solicitud", auditoria[0], StringComparison.Ordinal);

        var todos = string.Join('\n', _logs.Mensajes);
        Assert.DoesNotContain(Usuario, todos, StringComparison.Ordinal);
        Assert.DoesNotContain("Constructora", todos, StringComparison.Ordinal);
        Assert.DoesNotContain("Reforma", todos, StringComparison.Ordinal);
        Assert.DoesNotContain("nota privada", todos, StringComparison.Ordinal);
    }

    private sealed class ProveedorLogsMemoria : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _mensajes = new();

        public IEnumerable<string> Mensajes => _mensajes;

        public ILogger CreateLogger(string categoryName) => new LoggerMemoria(_mensajes);

        public void Dispose()
        {
        }

        private sealed class LoggerMemoria(ConcurrentQueue<string> mensajes) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                mensajes.Enqueue(formatter(state, exception));
        }
    }
}
