using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Tests.Helpers;

internal static class DbContextFactory
{
    internal static ILogisticsDbContext Create(IEnumerable<LogisticsOrder> orders)
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new TestDbContext(options);
        context.LogisticsOrders.AddRange(orders);
        context.SaveChanges();
        return context;
    }
}
