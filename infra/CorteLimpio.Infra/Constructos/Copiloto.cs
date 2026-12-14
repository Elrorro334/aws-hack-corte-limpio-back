using Amazon.CDK;
using Amazon.CDK.AWS.Bedrock;
using Amazon.CDK.AWS.IAM;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Copiloto : Construct
{
    private static readonly string[] PrefijosPerfil = ["us.", "eu.", "apac.", "global."];

    public Copiloto(Construct scope, string id, string modeloId) : base(scope, id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modeloId);

        if (modeloId.StartsWith("global.", StringComparison.Ordinal))
        {
            throw new ArgumentException("Solo se permiten perfiles de inferencia us. (ADR-0007).", nameof(modeloId));
        }

        var stack = Stack.Of(this);
        var prefijo = PrefijosPerfil.FirstOrDefault(p => modeloId.StartsWith(p, StringComparison.Ordinal));
        var modeloBase = prefijo is null ? modeloId : modeloId[prefijo.Length..];

        var recursos = new List<string>();
        if (prefijo is not null)
        {
            recursos.Add($"arn:{stack.Partition}:bedrock:{stack.Region}:{stack.Account}:inference-profile/{modeloId}");
            recursos.Add($"arn:{stack.Partition}:bedrock:*::foundation-model/{modeloBase}");
        }
        else
        {
            recursos.Add($"arn:{stack.Partition}:bedrock:{stack.Region}::foundation-model/{modeloBase}");
        }

        var guardrail = new CfnGuardrail(this, "Guardrail", new CfnGuardrailProps
        {
            Name = "corte-limpio-copiloto",
            Description = "Bloquea inyección de prompt y contenido dañino en descripciones, mensajes e imágenes de cotización.",
            BlockedInputMessaging = "La descripción contiene contenido no permitido.",
            BlockedOutputsMessaging = "La respuesta del copiloto fue bloqueada.",
            ContentPolicyConfig = new CfnGuardrail.ContentPolicyConfigProperty
            {
                FiltersConfig = new object[]
                {
                    Filtro("PROMPT_ATTACK", "HIGH", "NONE"),
                    Filtro("HATE", "MEDIUM", "MEDIUM"),
                    Filtro("INSULTS", "MEDIUM", "MEDIUM"),
                    Filtro("SEXUAL", "MEDIUM", "MEDIUM"),
                    Filtro("VIOLENCE", "MEDIUM", "MEDIUM"),
                    Filtro("MISCONDUCT", "MEDIUM", "MEDIUM")
                }
            }
        });

        var version = new CfnGuardrailVersion(this, "VersionGuardrail", new CfnGuardrailVersionProps
        {
            GuardrailIdentifier = guardrail.AttrGuardrailId,
            Description = "Versión fija usada por la Lambda: filtros de texto e imagen (spec 008)."
        });

        GuardrailId = guardrail.AttrGuardrailId;
        GuardrailVersion = version.AttrVersion;
        PermisoGuardrail = new PolicyStatement(new PolicyStatementProps
        {
            Sid = "AplicarGuardrailDelCopiloto",
            Actions = ["bedrock:ApplyGuardrail"],
            Resources = [guardrail.AttrGuardrailArn]
        });

        ModeloId = modeloId;
        Permiso = new PolicyStatement(new PolicyStatementProps
        {
            Sid = "InvocarModeloDelCopiloto",
            Actions = ["bedrock:InvokeModel"],
            Resources = [.. recursos]
        });
    }

    public string ModeloId { get; }

    public PolicyStatement Permiso { get; }

    public string GuardrailId { get; }

    public string GuardrailVersion { get; }

    public PolicyStatement PermisoGuardrail { get; }

    /// <summary>
    /// NFR-008-10: los filtros de contenido evalúan texto e imágenes de entrada. Bedrock rechaza IMAGE en
    /// PROMPT_ATTACK y en MISCONDUCT, así que esos dos solo evalúan texto.
    /// </summary>
    private static readonly string[] SoloTexto = ["PROMPT_ATTACK", "MISCONDUCT"];

    private static CfnGuardrail.ContentFilterConfigProperty Filtro(string tipo, string entrada, string salida) => new()
    {
        Type = tipo,
        InputStrength = entrada,
        OutputStrength = salida,
        InputModalities = SoloTexto.Contains(tipo) ? ["TEXT"] : ["TEXT", "IMAGE"],
        OutputModalities = ["TEXT"]
    };
}
