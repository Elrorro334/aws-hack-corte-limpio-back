using Amazon.CDK;
using CorteLimpio.Infra.Constructos;
using Constructs;

namespace CorteLimpio.Infra;

public sealed class CorteLimpioStack : Stack
{
    public CorteLimpioStack(Construct scope, string id, IStackProps props, ConfiguracionStack configuracion)
        : base(scope, id, props)
    {
        ArgumentNullException.ThrowIfNull(configuracion);

        Tags.SetTag("proyecto", "corte-limpio");

        var seguridad = new Seguridad(this, "Seguridad", configuracion.ConservarDatos);
        Datos = new Datos(this, "Datos", seguridad.Llave, configuracion.ConservarDatos);
        var copiloto = new Copiloto(this, "Copiloto", configuracion.BedrockModelId);
        Identidad = new Identidad(this, "Identidad", configuracion);
        Cargas = new Cargas(this, "Cargas", seguridad.Llave);
        Api = new Api(this, "Api", configuracion, Datos, copiloto, seguridad.Llave, Identidad, Cargas);
        Firewall = new Firewall(this, "Firewall", Api.RestApi);
        Observabilidad = new Observabilidad(this, "Observabilidad", Api, Firewall, seguridad.Llave, configuracion.CorreoAlertas);

        _ = new CfnOutput(this, "ApiUrl", new CfnOutputProps { Value = Api.RestApi.Url, Description = "URL base del API" });
        _ = new CfnOutput(this, "TablaPrincipal", new CfnOutputProps { Value = Datos.Principal.TableName });
        _ = new CfnOutput(this, "CognitoUserPoolId", new CfnOutputProps { Value = Identidad.UserPool.UserPoolId });
        _ = new CfnOutput(this, "CognitoClientId", new CfnOutputProps { Value = Identidad.Cliente.UserPoolClientId });
        _ = new CfnOutput(this, "CognitoDominio", new CfnOutputProps { Value = Identidad.Dominio.BaseUrl() });
        _ = new CfnOutput(this, "CognitoEmisor", new CfnOutputProps { Value = Identidad.Emisor });
    }

    public Datos Datos { get; }

    public Identidad Identidad { get; }

    public Cargas Cargas { get; }

    public Api Api { get; }

    public Firewall Firewall { get; }

    public Observabilidad Observabilidad { get; }
}
