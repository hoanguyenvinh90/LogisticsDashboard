namespace LogisticsDashboard.Domain.Entities;

public sealed class LogisticsOrder
{
    public int Id { get; init; }
    public string ClientId { get; init; } = string.Empty;
    public string OrderId { get; init; } = string.Empty;
    public DateOnly OrderDate { get; init; }
    public DateOnly? DeliveryDate { get; init; }
    public string? Carrier { get; init; }
    public string? OriginCity { get; init; }
    public string? DestinationCity { get; init; }
    public string? Status { get; init; }
    public string? Sku { get; init; }
    public string? ProductCategory { get; init; }
    public int? Quantity { get; init; }
    public decimal? UnitPriceUsd { get; init; }
    public decimal? OrderValueUsd { get; init; }
    public bool? IsPromo { get; init; }
    public decimal? PromoDiscountPct { get; init; }
    public string? Region { get; init; }
    public string? Warehouse { get; init; }
}
