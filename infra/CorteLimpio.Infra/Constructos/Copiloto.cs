using Amazon.CDK;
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
}
