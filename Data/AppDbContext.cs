using BookApp.Models;
using Microsoft.EntityFrameworkCore;

namespace BookApp.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> opt)
        : base(opt) { }

    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookFile> BookFiles => Set<BookFile>();
    public DbSet<BookFileContent> BookFileContents => Set<BookFileContent>();
    public DbSet<User> Users => Set<User>();
    public DbSet<DataProtectionKeyRecord> DataProtectionKeys => Set<DataProtectionKeyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<BookFile>()
            .HasIndex(bf => bf.BookId)
            .IsUnique();

        modelBuilder.Entity<BookFile>()
            .HasOne(bf => bf.Book)
            .WithOne(b => b.BookFile)
            .HasForeignKey<BookFile>(bf => bf.BookId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<BookFileContent>()
            .HasIndex(bfc => bfc.BookId)
            .IsUnique();

        modelBuilder.Entity<BookFileContent>()
            .HasOne(bfc => bfc.Book)
            .WithOne()
            .HasForeignKey<BookFileContent>(bfc => bfc.BookId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
