using Amazon.CDK;
using Constructs;

namespace CorteLimpio.Infra;

public sealed class CorteLimpioStack : Stack
{
    public CorteLimpioStack(Construct scope, string id, IStackProps props) : base(scope, id, props)
    {
        Tags.SetTag("proyecto", "corte-limpio");
    }
}
