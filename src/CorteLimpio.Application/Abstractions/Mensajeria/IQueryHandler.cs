using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Abstractions.Mensajeria;

public interface IQuery<TResponse>;

public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken);
}
