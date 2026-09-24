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
        public async Task DeleteAsync_es_borrado_suave_el_libro_pasa_a_la_papelera()
        {
            var book = NewBook("Don Quijote");
            await _repo.AddAsync(book);

            await _repo.DeleteAsync(book.Id);

            Assert.Equal(0, await _repo.CountAsync());
            Assert.Empty(await _repo.GetAllAsync());
            Assert.Equal("Don Quijote", Assert.Single(await _repo.GetTrashAsync()).Title);
        }

        [Fact]
        public async Task RestoreAsync_devuelve_el_libro_de_la_papelera_a_la_biblioteca()
        {
            var book = NewBook("Don Quijote");
            await _repo.AddAsync(book);
            await _repo.DeleteAsync(book.Id);

            await _repo.RestoreAsync(book.Id);

            Assert.Single(await _repo.GetAllAsync());
            Assert.Empty(await _repo.GetTrashAsync());
        }

        [Fact]
        public async Task PermanentlyDeleteAsync_borra_de_verdad()
        {
            var book = NewBook("Don Quijote");
            await _repo.AddAsync(book);
            await _repo.DeleteAsync(book.Id);

            await _repo.PermanentlyDeleteAsync(book.Id);

            Assert.Empty(await _repo.GetAllAsync());
            Assert.Empty(await _repo.GetTrashAsync());
        }

        [Fact]
        public async Task PurgeExpiredTrashAsync_borra_solo_lo_que_supera_el_periodo_de_retencion()
        {
            var antiguo = NewBook("Antiguo");
            var reciente = NewBook("Reciente");
            await _repo.AddAsync(antiguo);
            await _repo.AddAsync(reciente);
            await _repo.DeleteAsync(antiguo.Id);
            await _repo.DeleteAsync(reciente.Id);

            // Se envejece a mano la fecha de borrado de uno de los dos
            using (var db = new BookDbContext(_dbPath))
            {
                var row = db.Books.Single(b => b.Id == antiguo.Id);
                row.DeletedDate = DateTime.Now.AddDays(-(BookRepository.TrashRetentionDays + 1));
                db.SaveChanges();
            }

            var purged = await _repo.PurgeExpiredTrashAsync();

            Assert.Equal(1, purged);
            Assert.Equal("Reciente", Assert.Single(await _repo.GetTrashAsync()).Title);
        }

        [Fact]
        public async Task GetByIsbnAsync_no_encuentra_libros_en_la_papelera()
        {
            var book = NewBook("Don Quijote", isbn: "843760494X");
            await _repo.AddAsync(book);
            await _repo.DeleteAsync(book.Id);

            Assert.Null(await _repo.GetByIsbnAsync("843760494X"));
        }

        // El índice único del ISBN está filtrado a libros activos (ver BookDbContext): un libro en
        // la papelera no debe impedir volver a añadir el mismo ISBN.
        [Fact]
        public async Task AddAsync_permite_reusar_el_isbn_de_un_libro_en_la_papelera()
        {
            var original = NewBook("Don Quijote", isbn: "843760494X");
            await _repo.AddAsync(original);
            await _repo.DeleteAsync(original.Id);

            await _repo.AddAsync(NewBook("Don Quijote", isbn: "843760494X"));

            Assert.Single(await _repo.GetAllAsync());
            Assert.Single(await _repo.GetTrashAsync());
        }

        [Fact]
        public async Task RestoreAsync_con_isbn_ya_activo_falla_sin_bloquear_operaciones_posteriores()
        {
            var original = NewBook("Don Quijote", isbn: "843760494X");
            await _repo.AddAsync(original);
            await _repo.DeleteAsync(original.Id);
            await _repo.AddAsync(NewBook("Don Quijote (nuevo)", isbn: "843760494X"));

            await Assert.ThrowsAsync<DbUpdateException>(() => _repo.RestoreAsync(original.Id));

            // Si el cambio fallido se quedara pendiente, este guardado también fallaría
            await _repo.AddAsync(NewBook("Rayuela"));
            Assert.Equal(2, await _repo.CountAsync());
            Assert.Single(await _repo.GetTrashAsync());
        }

        [Fact]
        public async Task AddAsync_tras_isbn_duplicado_fallido_no_bloquea_operaciones_posteriores()
        {
            await _repo.AddAsync(NewBook("Don Quijote", isbn: "843760494X"));
            await Assert.ThrowsAsync<DbUpdateException>(() => _repo.AddAsync(NewBook("Duplicado", isbn: "843760494X")));

            var otro = NewBook("Rayuela");
            await _repo.AddAsync(otro);
            await _repo.DeleteAsync(otro.Id);

            Assert.Single(await _repo.GetAllAsync());
        }

        [Fact]
        public async Task UpdateAsync_conserva_la_fecha_de_alta_y_guarda_los_campos_nuevos()
        {
            var book = NewBook("Don Quijote");
            book.AddedDate = new DateTime(2020, 1, 15);
            await _repo.AddAsync(book);

            // Como hace el diálogo de edición: una instancia nueva, con AddedDate por defecto (ahora)
            var edited = NewBook("Don Quijote");
            edited.Id = book.Id;
            edited.Rating = 4;
            edited.Tags = "favorito, clásico";
            edited.ReadingStatus = ReadingStatus.Leido;
            edited.FinishedDate = new DateTime(2026, 9, 1);
            await _repo.UpdateAsync(edited);

            // Segunda edición seguida: no debe chocar con la instancia anterior aún en seguimiento
            var editedAgain = NewBook("Don Quijote de la Mancha");
            editedAgain.Id = book.Id;
            await _repo.UpdateAsync(editedAgain);

            var saved = Assert.Single(await _repo.GetAllAsync());
            Assert.Equal(new DateTime(2020, 1, 15), saved.AddedDate);
            Assert.Equal("Don Quijote de la Mancha", saved.Title);
            Assert.Equal(0, saved.Rating); // la segunda edición lo dejó sin puntuar
        }

        [Fact]
        public async Task Los_campos_de_lectura_puntuacion_y_etiquetas_se_guardan()
        {
            var book = NewBook("Don Quijote");
            book.Rating = 5;
            book.Tags = "favorito, clásico";
            book.ReadingStatus = ReadingStatus.Leido;
            book.FinishedDate = new DateTime(2026, 9, 1);
            await _repo.AddAsync(book);

            var saved = Assert.Single(await _repo.GetAllAsync());
            Assert.Equal(5, saved.Rating);
            Assert.Equal("favorito, clásico", saved.Tags);
            Assert.Equal(ReadingStatus.Leido, saved.ReadingStatus);
            Assert.Equal(new DateTime(2026, 9, 1), saved.FinishedDate);
        }

        [Fact]
        public async Task ImportAsync_cuenta_anadidos_y_duplicados_sin_descartar_el_resto_del_lote()
        {
            await _repo.AddAsync(NewBook("Don Quijote", isbn: "843760494X"));

            var (added, duplicates) = await _repo.ImportAsync(new[]
            {
                NewBook("Rayuela", isbn: "9788420471839"),
                NewBook("Don Quijote (repetido)", isbn: "843760494X"),
                NewBook("Ficciones")
            });

            Assert.Equal(2, added);
            Assert.Equal(1, duplicates);
            Assert.Equal(3, await _repo.CountAsync());
        }

        [Fact]
        public async Task BackupToAsync_crea_una_copia_que_se_abre_como_biblioteca()
        {
            await _repo.AddAsync(NewBook("Don Quijote", isbn: "843760494X"));
            var backupPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            try
            {
                await _repo.BackupToAsync(backupPath);

                using var copy = new BookRepository(new BookDbContext(backupPath));
                Assert.Equal("Don Quijote", Assert.Single(await copy.GetAllAsync()).Title);
            }
            finally
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                if (File.Exists(backupPath)) File.Delete(backupPath);
            }
        }

        [Fact]
        public async Task VacuumAsync_no_pierde_datos()
        {
            await _repo.AddAsync(NewBook("Don Quijote"));
            var borrado = NewBook("Borrado");
            await _repo.AddAsync(borrado);
            await _repo.PermanentlyDeleteAsync(borrado.Id);

            await _repo.VacuumAsync();

            Assert.Equal("Don Quijote", Assert.Single(await _repo.GetAllAsync()).Title);
        }

        // Las bibliotecas creadas por versiones anteriores de la app usaban EnsureCreated() y no
        // tienen historial de migraciones: al abrirlas deben conservar sus datos y quedar migradas.
        // Se crea con el SQL exacto que generaba EnsureCreated() con el modelo de entonces (no con
        // el modelo actual, que ya tiene las columnas que añaden las migraciones posteriores).
        [Fact]
        public async Task Abre_una_biblioteca_creada_con_EnsureCreated_sin_perder_datos()
        {
            var legacyPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            try
            {
                using (var legacy = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={legacyPath}"))
                {
                    legacy.Open();
                    using var cmd = legacy.CreateCommand();
                    cmd.CommandText =
                        "CREATE TABLE \"Books\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Books\" PRIMARY KEY AUTOINCREMENT, " +
                        "\"ISBN\" TEXT NULL, \"Title\" TEXT NOT NULL, \"Author\" TEXT NOT NULL, \"Publisher\" TEXT NOT NULL, " +
                        "\"Year\" INTEGER NULL, \"CoverUrl\" TEXT NOT NULL, \"CoverData\" BLOB NULL, \"Notes\" TEXT NOT NULL, " +
                        "\"AddedDate\" TEXT NOT NULL);" +
                        "CREATE UNIQUE INDEX \"IX_Books_ISBN\" ON \"Books\" (\"ISBN\");" +
                        "INSERT INTO \"Books\" (\"ISBN\", \"Title\", \"Author\", \"Publisher\", \"CoverUrl\", \"Notes\", \"AddedDate\") " +
                        "VALUES ('843760494X', 'Libro antiguo', 'Autor', 'Editorial', '', '', '2026-08-12 13:00:00');";
                    cmd.ExecuteNonQuery();
                }

                using (var repo = new BookRepository(new BookDbContext(legacyPath)))
                {
                    var saved = Assert.Single(await repo.GetAllAsync());
                    Assert.Equal("Libro antiguo", saved.Title);
                    Assert.Equal(ReadingStatus.Pendiente, saved.ReadingStatus);
                    Assert.Equal(0, saved.Rating);
                    Assert.Equal(string.Empty, saved.Tags);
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
