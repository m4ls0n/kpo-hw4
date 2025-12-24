using Microsoft.EntityFrameworkCore;
using PaymentsService.Data;
using PaymentsService.Data.Entities;
using PaymentsService.Middleware;

namespace PaymentsService.Api;

/// <summary>
/// DTO для AmountRequest
/// </summary>
public sealed record AmountRequest(decimal Amount);