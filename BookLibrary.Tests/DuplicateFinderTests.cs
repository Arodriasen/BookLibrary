using BookLibrary.Models;
using BookLibrary.Services;
using BookLibrary.ViewModels;

namespace BookLibrary.Tests
{
    public class DuplicateFinderTests
    {
        private static Book B(string title, string author = "Autor", string? isbn = null, bool wishlist = false, int day = 1) =>
            new() { Title = title, Author = author, ISBN = isbn, IsWishlist = wishlist, AddedDate = new DateTime(2026, 1, day) };

        [Fact]
        public void El_mismo_isbn_en_formato_10_y_13_es_duplicado()
        {
            var groups = DuplicateFinder.FindGroups(new[]
            {
                B("Don Quijote", isbn: "843760494X"),
                B("Don Quijote de la Mancha", "Cervantes", isbn: "9788437604947"),
                B("Rayuela", isbn: "9788420471839")
            });

            var group = Assert.Single(groups);
            Assert.Equal(2, group.Count);
        }

        [Fact]
        public void El_mismo_titulo_y_autor_es_duplicado_sin_importar_mayusculas_ni_espacios()
        {
            var groups = DuplicateFinder.FindGroups(new[]
            {
                B("Rayuela", "Julio Cortázar"),
                B("  rayuela ", "julio  cortázar"),
                B("Rayuela", "Otro autor")
            });

            Assert.Equal(2, Assert.Single(groups).Count);
        }

        // A y B comparten ISBN, B y C título+autor: los tres son el mismo libro
        [Fact]
        public void Las_coincidencias_se_encadenan_en_un_solo_grupo()
        {
            var groups = DuplicateFinder.FindGroups(new[]
            {
                B("Don Quijote", "Cervantes", isbn: "843760494X"),
                B("El Quijote", "Miguel de Cervantes", isbn: "9788437604947"),
                B("El Quijote", "Miguel de Cervantes")
            });

            Assert.Equal(3, Assert.Single(groups).Count);
        }

        [Fact]
        public void La_biblioteca_y_la_lista_de_deseos_no_se_mezclan()
        {
            var groups = DuplicateFinder.FindGroups(new[]
            {
                B("Rayuela"),
                B("Rayuela", wishlist: true)
            });

            Assert.Empty(groups);
        }

        [Fact]
        public void Se_propone_conservar_el_que_tiene_mas_datos_y_a_igualdad_el_mas_antiguo()
        {
            var bare = B("Rayuela", day: 1);
            var complete = B("Rayuela", day: 5);
            complete.CoverData = new byte[] { 1, 2, 3 };
            complete.Rating = 4;

            Assert.Same(complete, DuplicateFinder.SuggestKeep(new[] { bare, complete }));

            var older = B("Ficciones", day: 1);
            var newer = B("Ficciones", day: 9);
            Assert.Same(older, DuplicateFinder.SuggestKeep(new[] { newer, older }));
        }

        [Fact]
        public void El_grupo_quita_los_no_elegidos_salvo_si_no_son_duplicados()
        {
            var a = B("Rayuela", day: 1);
            var b = B("Rayuela", day: 2);
            var group = new DuplicateGroupViewModel(new List<Book> { a, b }, 0);

            // Propuesta por defecto: el más antiguo (a igualdad de datos)
            Assert.Equal(new[] { b }, group.BooksToRemove());

            group.Candidates.Single(c => c.Book == b).IsKeep = true;
            group.Candidates.Single(c => c.Book == a).IsKeep = false;
            Assert.Equal(new[] { a }, group.BooksToRemove());

            group.KeepAll = true;
            Assert.Empty(group.BooksToRemove());
        }
    }
}
