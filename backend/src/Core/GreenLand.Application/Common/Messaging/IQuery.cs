using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Messaging;

public interface IQuery<TResponse> : IRequest<TResponse>
    where TResponse : Result;
