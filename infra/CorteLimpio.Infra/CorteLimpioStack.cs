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
        Api = new Api(this, "Api", configuracion, Datos, copiloto, seguridad.Llave);

        _ = new CfnOutput(this, "ApiUrl", new CfnOutputProps { Value = Api.RestApi.Url, Description = "URL base del API" });
        _ = new CfnOutput(this, "TablaPrincipal", new CfnOutputProps { Value = Datos.Principal.TableName });
    }

    public Datos Datos { get; }

    public Api Api { get; }
}
