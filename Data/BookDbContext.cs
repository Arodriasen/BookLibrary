using System.IO;
using BookLibrary.Models;
using Microsoft.EntityFrameworkCore;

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
            // Índice único FILTRADO (índice parcial de SQLite): solo cuenta entre libros activos.
            // Sin el filtro, un libro en la papelera seguiría "ocupando" su ISBN y volver a
            // añadirlo antes de que caduque fallaría con una violación de índice único, aunque
            // GetByIsbnAsync (el aviso de "ya lo tienes") sí ignora la papelera. SQLite ya permite
            // varias filas NULL en un índice único, así que los libros sin ISBN no dan problemas.
            modelBuilder.Entity<Book>()
                .HasIndex(b => b.ISBN)
                .IsUnique()
                .HasFilter("\"DeletedDate\" IS NULL");
        }
    }
}
