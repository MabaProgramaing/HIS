using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Messaging;

public interface ICommand : IRequest<Result>, IBaseCommand;

public interface ICommand<TResponse> : IRequest<TResponse>, IBaseCommand
    where TResponse : Result;

public interface IBaseCommand;
