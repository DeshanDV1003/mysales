using Microsoft.EntityFrameworkCore;
using MySales.Core;

namespace MySales.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<User>()
          .HasIndex(x => x.Email)
          .IsUnique();

        mb.Entity<Customer>()
          .HasIndex(x => x.Code)
          .IsUnique();

        mb.Entity<Item>()
          .HasIndex(x => x.Code)
          .IsUnique();

        mb.Entity<Invoice>()
          .HasMany(i => i.Lines)
          .WithOne(l => l.Invoice!)
          .HasForeignKey(l => l.InvoiceId)
          .OnDelete(DeleteBehavior.Cascade);

        // decimal precision
        mb.Entity<Item>().Property(p => p.Price).HasColumnType("decimal(18,2)");
        mb.Entity<Item>().Property(p => p.Stock).HasColumnType("decimal(18,2)");
        mb.Entity<Invoice>().Property(p => p.Total).HasColumnType("decimal(18,2)");
        mb.Entity<InvoiceLine>().Property(p => p.Price).HasColumnType("decimal(18,2)");
        mb.Entity<InvoiceLine>().Property(p => p.Qty).HasColumnType("decimal(18,2)");
    }
}
