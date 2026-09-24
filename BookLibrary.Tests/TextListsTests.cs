using BookLibrary.Data;
using BookLibrary.Models;
using BookLibrary.Services;
using BookLibrary.ViewModels;

namespace BookLibrary.Tests
{
    public class TextListsTests : IDisposable
    {
        private readonly string _dbPath;
        private readonly BookRepository _repo;

        public TextListsTests()
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
            _repo = new BookRepository(new BookDbContext(_dbPath));
        }

        public void Dispose()
        {
            _repo.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        [Fact]
        public void Normalize_separa_por_comas_quita_espacios_vacios_y_repetidos_sin_distinguir_mayusculas()
        {
            Assert.Equal("Novela, Ensayo", TextLists.Normalize("Novela,novela , ,Ensayo"));
            Assert.Equal("Borges, Bioy Casares", TextLists.Normalize("Borges,Bioy Casares"));
            Assert.Equal(string.Empty, TextLists.Normalize(null));
        }

        [Fact]
        public void DistinctPreferringMostCommon_une_mayusculas_y_usa_la_forma_mas_habitual()
        {
            var values = TextLists.DistinctPreferringMostCommon(new[] { "Ficción", "ficción", "Ficción", " Ensayo " });

            Assert.Equal(new[] { "Ficción", "Ensayo" }, values);
        }

        [Fact]
        public async Task Los_autores_juntos_se_separan_en_el_filtro_y_filtran_por_cada_uno()
        {
            await _repo.AddAsync(new Book { Title = "Seis problemas", Author = "Borges, Bioy Casares" });
            await _repo.AddAsync(new Book { Title = "Ficciones", Author = "Borges" });
            await _repo.AddAsync(new Book { Title = "La invención de Morel", Author = "Bioy Casares" });
            var vm = new MainViewModel(_repo, new BookApiService());
            await vm.LoadBooksAsync();

            Assert.Equal(new[] { "Bioy Casares", "Borges" }, vm.AuthorFilters.Select(f => f.Value));

            vm.AuthorFilters.Single(f => f.Value == "Bioy Casares").IsSelected = true;
            Assert.Equal(new[] { "La invención de Morel", "Seis problemas" }, vm.Books.Select(b => b.Title));
        }

        [Fact]
        public async Task Los_generos_con_distinta_mayuscula_son_una_sola_opcion_de_filtro()
        {
            await _repo.AddAsync(new Book { Title = "A", Genre = "Ficción" });
            await _repo.AddAsync(new Book { Title = "B", Genre = "ficción, Ensayo" });
            await _repo.AddAsync(new Book { Title = "C", Genre = "Ficción" });
            var vm = new MainViewModel(_repo, new BookApiService());
            await vm.LoadBooksAsync();

            Assert.Equal(new[] { "Ensayo", "Ficción" }, vm.GenreFilters.Select(f => f.Value));

            vm.GenreFilters.Single(f => f.Value == "Ficción").IsSelected = true;
            Assert.Equal(3, vm.Books.Count);
        }

        [Fact]
        public async Task Las_estadisticas_cuentan_cada_autor_por_separado_y_sin_repetir()
        {
            await _repo.AddAsync(new Book { Title = "Seis problemas", Author = "Borges, Bioy Casares" });
            await _repo.AddAsync(new Book { Title = "Ficciones", Author = "borges" });
            await _repo.AddAsync(new Book { Title = "Novela", Genre = "Ficción, ficción" });
            var stats = new StatsViewModel(_repo);
            await stats.LoadAsync();

            Assert.Equal(2, stats.ByAuthor.Single(r => r.Label.Equals("Borges", StringComparison.OrdinalIgnoreCase)).Count);
            Assert.Equal(1, stats.ByAuthor.Single(r => r.Label == "Bioy Casares").Count);
            Assert.Equal(1, stats.ByGenre.Single().Count); // "Ficción, ficción" cuenta una vez
        }

        [Fact]
        public void Al_guardar_se_normalizan_autores_generos_y_etiquetas()
        {
            var vm = new BookEditViewModel(new BookApiService())
            {
                Title = "Seis problemas",
                Author = "Borges,Bioy Casares , borges",
                Genre = "Cuento,cuento",
                Tags = "firmado, Firmado"
            };

            var book = vm.ToBook();

            Assert.Equal("Borges, Bioy Casares", book.Author);
            Assert.Equal("Cuento", book.Genre);
            Assert.Equal("firmado", book.Tags);
        }
    }
}
