using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookLibrary.Data;
using BookLibrary.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookLibrary.Services
{
    public class BookRepository : IDisposable
    {
        private readonly BookDbContext _db;

        public BookRepository(BookDbContext db)
        {
            _db = db;
            MigrateDatabase();
        }

        public void Dispose() => _db.Dispose();

        // Aplica las migraciones de EF Core. Las bibliotecas creadas con versiones anteriores de la
        // app se generaron con Database.EnsureCreated() y no tienen la tabla __EFMigrationsHistory.
        // Si se dejara que Migrate() actuase directamente sobre ellas, intentaría volver a crear la
        // tabla Books (ya existente, con datos reales) y fallaría. En ese caso se marca la migración
        // inicial como ya aplicada -- su esquema coincide exactamente con lo que creaba
        // EnsureCreated() -- sin ejecutarla; a partir de ahí Migrate() aplica con normalidad el
        // resto de migraciones.
        private void MigrateDatabase()
        {
            var historyRepository = _db.GetService<IHistoryRepository>();

            if (!historyRepository.Exists())
            {
                var booksTableExists = _db.Database.SqlQueryRaw<string>(
                    "SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'Books'").AsEnumerable().Any();

                if (booksTableExists)
                {
                    // Los ids de migración empiezan por la fecha, así que el primero es InitialCreate
                    var initialMigrationId = _db.GetService<IMigrationsAssembly>().Migrations.Keys.First();
                    _db.Database.ExecuteSqlRaw(historyRepository.GetCreateScript());
                    _db.Database.ExecuteSqlRaw(historyRepository.GetInsertScript(new HistoryRow(initialMigrationId, "8.0.8")));
                }
            }

            _db.Database.Migrate();
        }

        public async Task<List<Book>> GetAllAsync(string? search = null)
        {
            var query = _db.Books.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.ToLower();
                query = query.Where(b =>
                    b.Title.ToLower().Contains(search) ||
                    b.Author.ToLower().Contains(search) ||
                    (b.ISBN != null && b.ISBN.Contains(search)) ||
                    b.Publisher.ToLower().Contains(search));
            }

            return await query.OrderBy(b => b.Title).ToListAsync();
        }

        public async Task<Book?> GetByIsbnAsync(string isbn)
        {
            if (string.IsNullOrEmpty(isbn)) return null;
            return await _db.Books.FirstOrDefaultAsync(b => b.ISBN == isbn);
        }

        public async Task AddAsync(Book book)
        {
            _db.Books.Add(book);
            await _db.SaveChangesAsync();
        }

        public async Task UpdateAsync(Book book)
        {
            _db.Books.Update(book);
            await _db.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book != null)
            {
                _db.Books.Remove(book);
                await _db.SaveChangesAsync();
            }
        }

        public async Task<int> CountAsync() => await _db.Books.CountAsync();
    }
}
