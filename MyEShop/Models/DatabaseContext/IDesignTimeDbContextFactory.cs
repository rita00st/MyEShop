using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using System.IO;

namespace MyEShop.Models.DatabaseContext
{
    public class MyEshopContextFactory : IDesignTimeDbContextFactory<MyEshopContext>
    {
        public MyEshopContext CreateDbContext(string[] args)
        {
            // فایل appsettings.json را از مسیر جاری پیدا می‌کند
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();

            var connectionString = configuration.GetConnectionString("MyConnection");

            var optionsBuilder = new DbContextOptionsBuilder<MyEshopContext>();
            optionsBuilder.UseSqlServer(connectionString);

            return new MyEshopContext(optionsBuilder.Options);
        }
    }
}