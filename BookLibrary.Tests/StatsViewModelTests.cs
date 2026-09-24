using BookLibrary.Data;
using BookLibrary.Models;
using BookLibrary.Services;
using BookLibrary.ViewModels;

namespace BookLibrary.Tests
{
    public class StatsViewModelTests : IDisposable
    {
        private readonly string _dbPath;
        private readonly BookRepository _repo;

        public StatsViewModelTests()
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
        public async Task Calcula_totales_y_leidos_por_año_sin_contar_la_lista_de_deseos()
        {
            await _repo.AddAsync(new Book { Title = "A", Author = "Borges", Genre = "Cuento, Ficción", Pages = 200, ReadingStatus = ReadingStatus.Leido, FinishedDate = new DateTime(2025, 5, 1) });
            await _repo.AddAsync(new Book { Title = "B", Author = "Borges", Genre = "Ficción", Pages = 300, ReadingStatus = ReadingStatus.Leido, FinishedDate = new DateTime(2026, 2, 1) });
            await _repo.AddAsync(new Book { Title = "C", Author = "Cortázar", ReadingStatus = ReadingStatus.Leyendo, LoanedTo = "Ana" });
            await _repo.AddAsync(new Book { Title = "D", Author = "Cortázar" });
            await _repo.AddAsync(new Book { Title = "Deseado", Author = "Otro", ReadingStatus = ReadingStatus.Leido, IsWishlist = true });

            var vm = new StatsViewModel(_repo);
            await vm.LoadAsync();

            Assert.Equal(4, vm.TotalBooks);
            Assert.Equal(2, vm.ReadCount);
            Assert.Equal(1, vm.ReadingCount);
            Assert.Equal(1, vm.PendingCount);
            Assert.Equal("50%", vm.ReadPercentageText);
            Assert.Equal(1, vm.LoanedCount);
            Assert.Equal(500, vm.PagesRead);
            Assert.Equal(1, vm.WishlistCount);

            Assert.Equal(new[] { "2025", "2026" }, vm.ReadByYear.Select(r => r.Label));
            Assert.Equal(new[] { ("Borges", 2), ("Cortázar", 2) }, vm.ByAuthor.Select(r => (r.Label, r.Count)));
            // Un libro con varios géneros cuenta en cada uno
            Assert.Equal(("Ficción", 2), vm.ByGenre.Select(r => (r.Label, r.Count)).First());
        }
    }
}
