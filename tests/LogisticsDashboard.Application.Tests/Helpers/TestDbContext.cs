using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Tests.Helpers;

internal sealed class TestDbContext(DbContextOptions<TestDbContext> options)
    : DbContext(options), ILogisticsDbContext
{
    public DbSet<LogisticsOrder> LogisticsOrders => Set<LogisticsOrder>();
}
