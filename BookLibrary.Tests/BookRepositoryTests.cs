using BookLibrary.Data;
using BookLibrary.Models;
using BookLibrary.Services;
using Microsoft.EntityFrameworkCore;

namespace BookLibrary.Tests
{
    // Cada test usa su propio archivo SQLite temporal (no una BD compartida) para poder
    // correr en paralelo sin interferirse y dejar el disco limpio al terminar.
    public class BookRepositoryTests : IDisposable
    {
        private readonly string _dbPath;
        private readonly BookRepository _repo;

        public BookRepositoryTests()
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            _repo = new BookRepository(new BookDbContext(_dbPath));
        }

        public void Dispose()
        {
            _repo.Dispose();
            // EF Core/Microsoft.Data.Sqlite mantienen un pool de conexiones nativo: sin esto el
            // archivo .db sigue "en uso" un instante después de Dispose() y el borrado falla.
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private static Book NewBook(string title, string? isbn = null, string author = "Autor", string publisher = "Editorial") =>
            new() { Title = title, ISBN = isbn, Author = author, Publisher = publisher };

        [Fact]
        public async Task AddAsync_guarda_y_GetAllAsync_lo_devuelve_ordenado_por_titulo()
        {
            await _repo.AddAsync(NewBook("Rayuela"));
            await _repo.AddAsync(NewBook("Don Quijote"));

            var all = await _repo.GetAllAsync();

            Assert.Equal(new[] { "Don Quijote", "Rayuela" }, all.Select(b => b.Title));
        }

        [Theory]
        [InlineData("quijote")]
        [InlineData("CERVANTES")]
        [InlineData("843760494")]
        [InlineData("catedra")]
        public async Task GetAllAsync_busca_por_titulo_autor_isbn_o_editorial(string search)
        {
            await _repo.AddAsync(NewBook("Don Quijote", isbn: "8437604947", author: "Miguel de Cervantes", publisher: "Catedra"));
            await _repo.AddAsync(NewBook("Rayuela", isbn: "9788420471839", author: "Julio Cortazar", publisher: "Alfaguara"));

            var found = await _repo.GetAllAsync(search);

            Assert.Equal("Don Quijote", Assert.Single(found).Title);
        }

        [Fact]
        public async Task AddAsync_con_isbn_duplicado_lanza_DbUpdateException()
        {
            await _repo.AddAsync(NewBook("Don Quijote", isbn: "8437604947"));

            await Assert.ThrowsAsync<DbUpdateException>(() => _repo.AddAsync(NewBook("Otra edición", isbn: "8437604947")));
        }

        [Fact]
        public async Task AddAsync_permite_varios_libros_sin_isbn()
        {
            await _repo.AddAsync(NewBook("Apuntes 1"));
            await _repo.AddAsync(NewBook("Apuntes 2"));

            Assert.Equal(2, await _repo.CountAsync());
        }

        [Fact]
        public async Task GetByIsbnAsync_encuentra_el_libro()
        {
            await _repo.AddAsync(NewBook("Don Quijote", isbn: "8437604947"));

            Assert.Equal("Don Quijote", (await _repo.GetByIsbnAsync("8437604947"))?.Title);
            Assert.Null(await _repo.GetByIsbnAsync("0000000000"));
        }

        [Fact]
        public async Task DeleteAsync_borra_el_libro()
        {
            var book = NewBook("Don Quijote");
            await _repo.AddAsync(book);

            await _repo.DeleteAsync(book.Id);

            Assert.Equal(0, await _repo.CountAsync());
        }

        // Las bibliotecas creadas por versiones anteriores de la app usaban EnsureCreated() y no
        // tienen historial de migraciones: al abrirlas deben conservar sus datos y quedar migradas.
        [Fact]
        public async Task Abre_una_biblioteca_creada_con_EnsureCreated_sin_perder_datos()
        {
            var legacyPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            try
            {
                using (var legacy = new BookDbContext(legacyPath))
                {
                    legacy.Database.EnsureCreated();
                    legacy.Books.Add(NewBook("Libro antiguo", isbn: "8437604947"));
                    legacy.SaveChanges();
                }

                using (var repo = new BookRepository(new BookDbContext(legacyPath)))
                {
                    var all = await repo.GetAllAsync();
                    Assert.Equal("Libro antiguo", Assert.Single(all).Title);
                }

                using var check = new BookDbContext(legacyPath);
                Assert.Empty(check.Database.GetPendingMigrations());
            }
            finally
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                if (File.Exists(legacyPath)) File.Delete(legacyPath);
            }
        }
    }
}
