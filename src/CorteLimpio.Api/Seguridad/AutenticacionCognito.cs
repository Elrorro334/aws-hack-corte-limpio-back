using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace CorteLimpio.Api.Seguridad;

public static class AutenticacionCognito
{
    public const string ClaveEmisor = "COGNITO_AUTHORITY";
    public const string ClaveCliente = "COGNITO_CLIENT_ID";
    public static readonly TimeSpan ToleranciaReloj = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddAutenticacionCognito(
        this IServiceCollection services,
        IConfiguration configuracion,
        IHostEnvironment entorno)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(entorno);

        var emisor = configuracion[ClaveEmisor]?.Trim();
        var cliente = configuracion[ClaveCliente]?.Trim();

        if (string.IsNullOrEmpty(emisor) || string.IsNullOrEmpty(cliente))
        {
            if (!entorno.IsDevelopment())
            {
                throw new InvalidOperationException(
                    $"Faltan las variables {ClaveEmisor} y {ClaveCliente}; fuera de Development la API no arranca sin autenticación.");
            }

            services.AddAuthentication();
            return services;
        }

        if (!Uri.TryCreate(emisor, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"La variable {ClaveEmisor} debe ser una URL https absoluta.");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opciones =>
            {
                opciones.Authority = emisor;
                opciones.RequireHttpsMetadata = true;
                opciones.MapInboundClaims = false;
                opciones.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = emisor,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ClockSkew = ToleranciaReloj,
                    NameClaimType = "sub"
                };
                opciones.Events = new JwtBearerEvents
                {
                    OnTokenValidated = contexto =>
                    {
                        if (!EsTokenDeAcceso(contexto.Principal, cliente))
                        {
                            contexto.Fail("El token no es de acceso para este cliente.");
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        return services;
    }

    public static bool EsTokenDeAcceso(ClaimsPrincipal? usuario, string cliente) =>
        usuario is not null
        && string.Equals(usuario.FindFirstValue("token_use"), "access", StringComparison.Ordinal)
        && string.Equals(usuario.FindFirstValue("client_id"), cliente, StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(usuario.FindFirstValue("sub"));
}
