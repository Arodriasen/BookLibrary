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

        // Días que un libro permanece en la papelera antes de borrarse para siempre. Lo usan tanto
        // PurgeExpiredTrashAsync como la cuenta atrás de la papelera (DeletedDateToDaysLeftConverter).
        public const int TrashRetentionDays = 7;

        public async Task<List<Book>> GetAllAsync(string? search = null)
        {
            var query = _db.Books.AsNoTracking().Where(b => b.DeletedDate == null);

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
            return await _db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.ISBN == isbn && b.DeletedDate == null);
        }

        public async Task AddAsync(Book book)
        {
            _db.Books.Add(book);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // El _db vive durante toda la sesión: si no se suelta aquí, la entidad fallida
                // (p. ej. por ISBN duplicado) se queda en Added y revienta el SIGUIENTE
                // SaveChangesAsync de cualquier operación, aunque no tenga nada que ver.
                _db.Entry(book).State = EntityState.Detached;
                throw;
            }
        }

        public async Task UpdateAsync(Book book)
        {
            // El DbContext vive durante toda la sesión, así que una edición anterior del mismo
            // libro puede seguir bajo seguimiento con otra instancia distinta. Hay que soltarla
            // antes de adjuntar la nueva o EF Core lanza un conflicto de clave.
            var tracked = _db.ChangeTracker.Entries<Book>()
                .FirstOrDefault(e => e.Entity.Id == book.Id && e.Entity != book);
            if (tracked != null)
                tracked.State = EntityState.Detached;

            // El diálogo de edición no conoce la fecha de alta original (siempre trae el valor
            // por defecto = ahora); hay que preservarla o cada edición la pisaría.
            book.AddedDate = await _db.Books.AsNoTracking()
                .Where(b => b.Id == book.Id)
                .Select(b => b.AddedDate)
                .FirstOrDefaultAsync();

            _db.Books.Update(book);
            await _db.SaveChangesAsync();
        }

        // Borrado suave: el libro pasa a la papelera (ver GetTrashAsync) en vez de borrarse de
        // verdad, para poder recuperarlo. PurgeExpiredTrashAsync limpia lo antiguo.
        public async Task DeleteAsync(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book != null)
            {
                book.DeletedDate = DateTime.Now;
                await _db.SaveChangesAsync();
            }
        }

        public async Task RestoreAsync(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book != null)
            {
                book.DeletedDate = null;
                try
                {
                    await _db.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    // Ya hay otro libro activo con el mismo ISBN: se suelta la entidad para que el
                    // cambio fallido no se quede pendiente y rompa el siguiente SaveChangesAsync.
                    _db.Entry(book).State = EntityState.Detached;
                    throw;
                }
            }
        }

        public async Task<List<Book>> GetTrashAsync()
        {
            return await _db.Books.AsNoTracking()
                .Where(b => b.DeletedDate != null)
                .OrderByDescending(b => b.DeletedDate)
                .ToListAsync();
        }

        // Borrado real, sin paso por la papelera — usado por "Eliminar definitivamente",
        // "Vaciar papelera" y por la limpieza automática de la papelera caducada.
        public async Task PermanentlyDeleteAsync(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book != null)
            {
                _db.Books.Remove(book);
                await _db.SaveChangesAsync();
            }
        }

        // Se llama al abrir la biblioteca: borra de verdad lo que lleva más de retentionDays en la papelera
        public async Task<int> PurgeExpiredTrashAsync(int retentionDays = TrashRetentionDays)
        {
            var cutoff = DateTime.Now.AddDays(-retentionDays);
            var expired = await _db.Books.Where(b => b.DeletedDate != null && b.DeletedDate < cutoff).ToListAsync();
            if (expired.Count == 0) return 0;

            _db.Books.RemoveRange(expired);
            await _db.SaveChangesAsync();
            return expired.Count;
        }

        public async Task<int> CountAsync() => await _db.Books.CountAsync(b => b.DeletedDate == null);

        // Copia de seguridad consistente del .db mientras la app lo sigue usando: VACUUM INTO es el
        // mecanismo nativo de SQLite para esto, más seguro que copiar el archivo con la conexión
        // abierta. Como efecto secundario la copia sale ya compactada. El destino no debe existir.
        public async Task BackupToAsync(string destinationPath) =>
            await _db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", destinationPath);

        // Compacta el archivo .db, eliminando físicamente lo que ocupaban los libros borrados.
        // Reescribe el archivo entero, por eso es una acción manual (Ajustes) y no automática.
        public async Task VacuumAsync() => await _db.Database.ExecuteSqlRawAsync("VACUUM");

        // Inserta varios libros importados de golpe. Cada uno se guarda por separado para que un
        // ISBN duplicado no descarte el resto del lote; la entidad fallida se suelta del
        // seguimiento del contexto (si no, EF reintentaría guardarla en cada fila siguiente).
        public async Task<(int Added, int Duplicates)> ImportAsync(IEnumerable<Book> books)
        {
            int added = 0, duplicates = 0;

            foreach (var book in books)
            {
                _db.Books.Add(book);
                try
                {
                    await _db.SaveChangesAsync();
                    added++;
                }
                catch (DbUpdateException)
                {
                    _db.Entry(book).State = EntityState.Detached;
                    duplicates++;
                }
            }

            return (added, duplicates);
        }
    }
}
