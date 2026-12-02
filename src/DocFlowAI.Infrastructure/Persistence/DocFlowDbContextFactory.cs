using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DocFlowAI.Infrastructure.Persistence;

public sealed class DocFlowDbContextFactory : IDesignTimeDbContextFactory<DocFlowDbContext>
{
    public DocFlowDbContext CreateDbContext(string[] args)
    {
        var connStr = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                      ?? "Server=(localdb)\\MSSQLLocalDB;Database=DocFlowAI_Dev;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var optionsBuilder = new DbContextOptionsBuilder<DocFlowDbContext>();
        optionsBuilder.UseSqlServer(connStr);
        return new DocFlowDbContext(optionsBuilder.Options);
    }
}
