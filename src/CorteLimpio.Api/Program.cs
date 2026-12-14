using System.Text.Json.Serialization;
using Amazon.Lambda.AspNetCoreServer.Hosting;
using CorteLimpio.Api.Configuracion;
using CorteLimpio.Api.Errores;
using CorteLimpio.Api.Seguridad;
using CorteLimpio.Application;
using CorteLimpio.Application.Abstractions.Puertos;
using CorteLimpio.Infrastructure;
using CorteLimpio.Infrastructure.Configuracion;
using Microsoft.AspNetCore.Mvc;

const string PoliticaCors = "frontend";

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AgregarParametrosSsm(builder.Configuration);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActualHttp>();
builder.Services.AddAutenticacionCognito(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization();
builder.Services.AddExceptionHandler<ManejadorExcepciones>();
builder.Services.AddProblemDetails();

builder.Services
    .AddControllers(opciones => opciones.Filters.Add<RequiereUsuarioFilter>())
    .AddJsonOptions(opciones =>
    {
        opciones.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        opciones.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        opciones.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    });
builder.Services.Configure<ApiBehaviorOptions>(opciones =>
    opciones.InvalidModelStateResponseFactory = RespuestaModeloInvalido.Crear);

var origenes = builder.Configuration[OpcionesCorteLimpio.ClaveCors]?
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
builder.Services.AddCors(opciones => opciones.AddPolicy(PoliticaCors, politica => politica
    .WithOrigins(origenes)
    .WithMethods("GET", "POST", "PUT")
    .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
    .SetPreflightMaxAge(TimeSpan.FromHours(1))));

builder.Services.AddOpenApi();
builder.Services.AddAWSLambdaHosting(LambdaEventSource.RestApi);

var app = builder.Build();

app.UseExceptionHandler();
app.UseEncabezadosSeguridad();
app.UseCors(PoliticaCors);
app.UseLimiteCuerpo(EncabezadosSeguridad.LimiteCuerpoBytes);
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

await app.RunAsync().ConfigureAwait(false);

