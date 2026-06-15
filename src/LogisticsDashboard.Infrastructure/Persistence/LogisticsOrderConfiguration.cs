using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LogisticsDashboard.Infrastructure.Persistence;

public sealed class LogisticsOrderConfiguration : IEntityTypeConfiguration<LogisticsOrder>
{
    public void Configure(EntityTypeBuilder<LogisticsOrder> builder)
    {
        builder.ToTable("logistics_orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id");
        builder.Property(o => o.ClientId).HasColumnName("client_id").HasMaxLength(50).IsRequired();
        builder.Property(o => o.OrderId).HasColumnName("order_id").HasMaxLength(50).IsRequired();
        builder.HasIndex(o => o.OrderId).IsUnique();
        builder.Property(o => o.OrderDate).HasColumnName("order_date");
        builder.Property(o => o.DeliveryDate).HasColumnName("delivery_date");
        builder.Property(o => o.Carrier).HasColumnName("carrier").HasMaxLength(100);
        builder.Property(o => o.OriginCity).HasColumnName("origin_city").HasMaxLength(100);
        builder.Property(o => o.DestinationCity).HasColumnName("destination_city").HasMaxLength(100);
        builder.Property(o => o.Status).HasColumnName("status").HasMaxLength(50);
        builder.Property(o => o.Sku).HasColumnName("sku").HasMaxLength(100);
        builder.Property(o => o.ProductCategory).HasColumnName("product_category").HasMaxLength(100);
        builder.Property(o => o.Quantity).HasColumnName("quantity");
        builder.Property(o => o.UnitPriceUsd).HasColumnName("unit_price_usd").HasPrecision(10, 2);
        builder.Property(o => o.OrderValueUsd).HasColumnName("order_value_usd").HasPrecision(10, 2);
        builder.Property(o => o.IsPromo).HasColumnName("is_promo");
        builder.Property(o => o.PromoDiscountPct).HasColumnName("promo_discount_pct").HasPrecision(5, 2);
        builder.Property(o => o.Region).HasColumnName("region").HasMaxLength(100);
        builder.Property(o => o.Warehouse).HasColumnName("warehouse").HasMaxLength(100);
    }
}
