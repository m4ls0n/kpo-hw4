using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrdersService.Data;
using OrdersService.Data.Entities;
using OrdersService.Messaging;
using OrdersService.Middleware;
using Shared.Contracts.Contracts;

namespace OrdersService.Api;

/// <summary>
/// DTO для CreateOrderResponse
/// </summary>
public sealed record CreateOrderResponse(Guid OrderId, string Status);