using BookLibrary.Models;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace BookLibrary.Data
{
    public class BookDbContext : DbContext
    {
        private readonly string _dbPath;

        public BookDbContext(string dbPath)
        {
            _dbPath = dbPath;
        }

        public DbSet<Book> Books { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            options.UseSqlite($"Data Source={_dbPath}");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Book>()
                .HasIndex(b => b.ISBN)
                .IsUnique();
        }
    }
}
