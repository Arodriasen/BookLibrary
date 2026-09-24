using BookLibrary.Models;
using BookLibrary.Services;
using BookLibrary.ViewModels;

namespace BookLibrary.Tests
{
    public class BookEditViewModelTests
    {
        private readonly BookEditViewModel _vm = new(new BookApiService()) { Title = "Don Quijote" };

        [Fact]
        public void Marcar_como_leido_propone_la_fecha_de_hoy_y_desmarcarlo_la_quita()
        {
            _vm.StatusText = "Leído";
            Assert.True(_vm.IsFinished);
            Assert.Equal(DateTime.Today, _vm.FinishedDate);

            _vm.StatusText = "Leyendo";
            Assert.False(_vm.IsFinished);
            Assert.Null(_vm.FinishedDate);
        }

        [Fact]
        public void SetRating_pulsar_la_misma_estrella_la_quita()
        {
            _vm.SetRatingCommand.Execute("4");
            Assert.Equal(4, _vm.Rating);

            _vm.SetRatingCommand.Execute("4");
            Assert.Equal(0, _vm.Rating);
        }

        [Fact]
        public void ToBook_normaliza_las_etiquetas_y_guarda_el_estado()
        {
            _vm.Tags = " favorito,,clásico , Favorito ";
            _vm.StatusText = "Leído";
            _vm.FinishedDate = new DateTime(2026, 9, 1);

            var book = _vm.ToBook();

            Assert.Equal("favorito, clásico", book.Tags);
            Assert.Equal(ReadingStatus.Leido, book.ReadingStatus);
            Assert.Equal(new DateTime(2026, 9, 1), book.FinishedDate);
        }

        [Fact]
        public void LoadFromBook_conserva_la_fecha_de_fin_de_un_libro_leido()
        {
            _vm.LoadFromBook(new Book
            {
                Title = "Rayuela",
                ReadingStatus = ReadingStatus.Leido,
                FinishedDate = new DateTime(2025, 3, 10),
                Rating = 3,
                Tags = "prestado"
            });

            Assert.Equal("Leído", _vm.StatusText);
            Assert.Equal(new DateTime(2025, 3, 10), _vm.FinishedDate);
            Assert.Equal(3, _vm.Rating);
            Assert.Equal("prestado", _vm.Tags);
        }

        [Fact]
        public void Prestar_propone_la_fecha_de_hoy_y_devolverlo_la_quita()
        {
            _vm.LoanedTo = "Ana";
            Assert.True(_vm.IsLoaned);
            Assert.Equal(DateTime.Today, _vm.LoanedDate);

            _vm.LoanedTo = "";
            Assert.False(_vm.IsLoaned);
            Assert.Null(_vm.LoanedDate);
        }

        [Fact]
        public void ToBook_guarda_los_campos_nuevos_y_normaliza_el_genero()
        {
            _vm.Genre = "Novela,  ficción , Novela";
            _vm.Pages = 0; // 0 páginas no tiene sentido: se guarda como vacío
            _vm.Language = " Español ";
            _vm.Location = "Salón";
            _vm.IsWishlist = true;
            _vm.LoanedTo = " Ana ";

            var book = _vm.ToBook();

            Assert.Equal("Novela, ficción", book.Genre);
            Assert.Null(book.Pages);
            Assert.Equal("Español", book.Language);
            Assert.Equal("Salón", book.Location);
            Assert.True(book.IsWishlist);
            Assert.Equal("Ana", book.LoanedTo);
            Assert.Equal(DateTime.Today, book.LoanedDate);
        }

        [Fact]
        public async Task SearchByTextAsync_sin_titulo_ni_autor_pide_escribirlos()
        {
            _vm.Title = "";
            _vm.Author = "";

            await _vm.SearchByTextAsync();

            Assert.Contains("título", _vm.ErrorMessage);
        }

        [Theory]
        [InlineData("es", "Español")]
        [InlineData("spa", "Español")]
        [InlineData("EN", "Inglés")]
        [InlineData("cat", "Catalán")]
        [InlineData("xx", "XX")]
        [InlineData(null, "")]
        public void LanguageName_unifica_los_codigos_de_Google_y_Open_Library(string? code, string expected)
        {
            Assert.Equal(expected, BookApiService.LanguageName(code));
        }
    }
}
