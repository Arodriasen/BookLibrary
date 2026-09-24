using BookLibrary.Data;
using BookLibrary.Models;
using BookLibrary.Services;
using BookLibrary.ViewModels;

namespace BookLibrary.Tests
{
    public class MainViewModelTests : IDisposable
    {
        private readonly string _dbPath;
        private readonly BookRepository _repo;
        private readonly MainViewModel _vm;

        public MainViewModelTests()
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            _repo = new BookRepository(new BookDbContext(_dbPath));
            _vm = new MainViewModel(_repo, new BookApiService());
        }

        public void Dispose()
        {
            _repo.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private async Task SeedAsync()
        {
            await _repo.AddAsync(new Book { Title = "Don Quijote", Author = "Cervantes", Rating = 5, Tags = "clásico, favorito", ReadingStatus = ReadingStatus.Leido });
            await _repo.AddAsync(new Book { Title = "Rayuela", Author = "Cortázar", Rating = 3, Tags = "prestado", ReadingStatus = ReadingStatus.Leyendo });
            await _repo.AddAsync(new Book { Title = "Ficciones", Author = "Borges", Rating = 0, Tags = "", ReadingStatus = ReadingStatus.Pendiente });
            await _vm.LoadBooksAsync();
        }

        private List<string> Titles() => _vm.Books.Select(b => b.Title).ToList();

        [Fact]
        public void SplitTags_separa_por_comas_y_quita_espacios_y_vacias()
        {
            Assert.Equal(new[] { "clásico", "favorito" }, MainViewModel.SplitTags(" clásico , ,favorito "));
        }

        [Fact]
        public async Task Filtrar_por_estado_de_lectura()
        {
            await SeedAsync();

            _vm.StatusFilters.Single(f => f.Value == "Leyendo").IsSelected = true;

            Assert.Equal(new[] { "Rayuela" }, Titles());
            Assert.True(_vm.HasActiveFilters);
        }

        [Fact]
        public async Task Filtrar_por_puntuacion_incluye_sin_puntuar()
        {
            await SeedAsync();

            _vm.RatingFilters.Single(f => f.Value == "★★★★★").IsSelected = true;
            _vm.RatingFilters.Single(f => f.Value == "Sin puntuar").IsSelected = true;

            Assert.Equal(new[] { "Don Quijote", "Ficciones" }, Titles());
        }

        [Fact]
        public async Task Filtrar_por_una_etiqueta_encuentra_libros_con_varias()
        {
            await SeedAsync();

            _vm.TagFilters.Single(f => f.Value == "favorito").IsSelected = true;

            Assert.Equal(new[] { "Don Quijote" }, Titles());
        }

        [Fact]
        public async Task La_busqueda_tambien_mira_las_etiquetas()
        {
            await SeedAsync();

            _vm.SearchText = "prestado";

            Assert.Equal(new[] { "Rayuela" }, Titles());
        }

        [Fact]
        public async Task ClearFilters_vuelve_a_mostrar_todo()
        {
            await SeedAsync();
            _vm.StatusFilters.Single(f => f.Value == "Leído").IsSelected = true;

            _vm.ClearFiltersCommand.Execute(null);

            Assert.Equal(3, _vm.Books.Count);
            Assert.False(_vm.HasActiveFilters);
        }

        [Fact]
        public async Task Ordenar_por_puntuacion()
        {
            await SeedAsync();

            _vm.SortOption = MainViewModel.SortByRating;

            Assert.Equal(new[] { "Don Quijote", "Rayuela", "Ficciones" }, Titles());
        }

        [Fact]
        public async Task El_estado_vacio_distingue_biblioteca_vacia_de_filtros_sin_resultados()
        {
            await _vm.LoadBooksAsync();
            Assert.Equal("Tu biblioteca está vacía", _vm.EmptyStateTitle);

            await SeedAsync();
            _vm.SearchText = "no existe";
            Assert.Equal("Ningún libro coincide", _vm.EmptyStateTitle);
        }

        [Fact]
        public async Task La_lista_de_deseos_y_la_biblioteca_se_muestran_por_separado()
        {
            await SeedAsync();
            await _repo.AddAsync(new Book { Title = "El Aleph", Author = "Borges", IsWishlist = true });
            await _vm.LoadBooksAsync();

            Assert.DoesNotContain("El Aleph", Titles());

            _vm.ToggleWishlistViewCommand.Execute(null);

            Assert.Equal(new[] { "El Aleph" }, Titles());
            Assert.Equal("Lista de deseos", _vm.ViewTitle);
            // Las opciones de filtro salen solo de la vista actual
            Assert.Equal(new[] { "Borges" }, _vm.AuthorFilters.Select(f => f.Value));
        }

        [Fact]
        public async Task MoveToLibraryAsync_pasa_el_libro_de_la_lista_de_deseos_a_la_biblioteca()
        {
            await _repo.AddAsync(new Book { Title = "El Aleph", IsWishlist = true, AddedDate = new DateTime(2020, 1, 1) });
            await _vm.LoadBooksAsync();
            _vm.ToggleWishlistViewCommand.Execute(null);

            await _vm.MoveToLibraryAsync(_vm.Books.Single());

            Assert.Empty(_vm.Books);
            var saved = Assert.Single(await _repo.GetAllAsync());
            Assert.False(saved.IsWishlist);
            Assert.Equal(new DateTime(2020, 1, 1), saved.AddedDate);
        }

        [Fact]
        public async Task Filtrar_por_prestamo_y_por_genero()
        {
            await _repo.AddAsync(new Book { Title = "Prestado", LoanedTo = "Ana", Genre = "Novela, Ficción" });
            await _repo.AddAsync(new Book { Title = "En casa", Genre = "Ensayo" });
            await _vm.LoadBooksAsync();

            _vm.LoanFilters.Single(f => f.Value == "Prestados").IsSelected = true;
            Assert.Equal(new[] { "Prestado" }, Titles());

            _vm.ClearFiltersCommand.Execute(null);
            _vm.GenreFilters.Single(f => f.Value == "Ficción").IsSelected = true;
            Assert.Equal(new[] { "Prestado" }, Titles());
        }

        [Fact]
        public async Task La_busqueda_encuentra_a_quien_se_ha_prestado()
        {
            await _repo.AddAsync(new Book { Title = "Prestado", LoanedTo = "Ana" });
            await _repo.AddAsync(new Book { Title = "En casa" });
            await _vm.LoadBooksAsync();

            _vm.SearchText = "ana";

            Assert.Equal(new[] { "Prestado" }, Titles());
        }

        // Sin tocar la red: el ISBN ya está en la biblioteca (guardado como ISBN-10 y escaneado
        // como ISBN-13), así que el alta rápida avisa antes de llegar a buscar en las APIs.
        [Fact]
        public async Task QuickAddAsync_avisa_si_el_libro_ya_esta_aunque_sea_con_el_otro_formato_de_isbn()
        {
            await _repo.AddAsync(new Book { Title = "Don Quijote", ISBN = "843760494X" });
            await _vm.LoadBooksAsync();

            _vm.QuickAddIsbn = "978-84-376-0494-7";
            await _vm.QuickAddAsync();

            Assert.True(_vm.QuickAddIsError);
            Assert.Contains("Don Quijote", _vm.QuickAddMessage);
            Assert.Equal(string.Empty, _vm.QuickAddIsbn); // la caja queda lista para el siguiente
            Assert.Single(await _repo.GetAllAsync());
        }

        // Abrir otra biblioteca desde Ajustes: la lista pasa a mostrar la nueva y se limpian
        // búsqueda y filtros de la anterior
        [Fact]
        public async Task UseRepositoryAsync_cambia_a_otra_biblioteca_y_limpia_busqueda_y_filtros()
        {
            await SeedAsync();
            _vm.SearchText = "quijote";
            _vm.StatusFilters.Single(f => f.Value == "Leído").IsSelected = true;

            var otherPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            var other = new BookRepository(new BookDbContext(otherPath));
            try
            {
                await other.AddAsync(new Book { Title = "Libro de la otra biblioteca" });

                await _vm.UseRepositoryAsync(other);

                Assert.Equal(new[] { "Libro de la otra biblioteca" }, Titles());
                Assert.Equal(string.Empty, _vm.SearchText);
                Assert.False(_vm.HasActiveFilters);
            }
            finally
            {
                other.Dispose();
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                if (File.Exists(otherPath)) File.Delete(otherPath);
            }
        }
    }
}
