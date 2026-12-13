using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Application.Abstractions.Mensajeria;

public interface ICommand<TResponse>;

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken);
}
