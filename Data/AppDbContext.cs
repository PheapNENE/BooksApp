using BookApp.Models;
using Microsoft.EntityFrameworkCore;

namespace BookApp.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> opt)
        : base(opt) { }

    public DbSet<Book> Books => Set<Book>();
}