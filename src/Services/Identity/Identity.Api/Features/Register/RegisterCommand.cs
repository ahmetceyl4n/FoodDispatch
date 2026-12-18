using BuildingBlocks.Domain;
using MediatR;

namespace Identity.Api.Features.Register;

// Herkese açık kayıt sadece müşteri hesabı açar; restoran sahibi ve kurye bu yoldan kayıt olamaz.
public sealed record RegisterCommand(string Email, string Password) : IRequest<Result<Guid>>;
