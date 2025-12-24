using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrdersService.Data;
using OrdersService.Data.Entities;
using OrdersService.Messaging;
using OrdersService.Middleware;
using Shared.Contracts.Contracts;

namespace OrdersService.Api;

/// <summary>
/// DTO для CreateOrderRequest
/// </summary>
public sealed record CreateOrderRequest(decimal Amount, string? Description);