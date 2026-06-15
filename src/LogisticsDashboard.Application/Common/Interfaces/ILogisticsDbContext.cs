using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Common.Interfaces;

public interface ILogisticsDbContext
{
    DbSet<LogisticsOrder> LogisticsOrders { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
