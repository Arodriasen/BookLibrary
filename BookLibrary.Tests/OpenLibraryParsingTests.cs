using BookLibrary.Services;
using Newtonsoft.Json.Linq;

namespace BookLibrary.Tests
{
    // Respuestas reales (recortadas) de openlibrary.org/search.json. Cada resultado es una OBRA,
    // no una edición: idiomas y editoriales vienen de todas sus ediciones y traducciones.
    public class OpenLibraryParsingTests
    {
        [Fact]
        public void Una_obra_con_muchas_traducciones_no_rellena_idioma_ni_editorial()
        {
            var doc = JToken.Parse("""
                {
                  "title": "Rayuela",
                  "author_name": ["Julio Cortázar"],
                  "publisher": ["Solum Forlag", "Seix Barral"],
                  "first_publish_year": 1963,
                  "number_of_pages_median": 633,
                  "language": ["ukr", "srp", "pol", "spa", "eng"],
                  "cover_i": 1047466
                }
                """);

            var book = BookApiService.ParseOpenLibraryDoc(doc);

            Assert.Equal("Rayuela", book.Title);
            Assert.Equal("Julio Cortázar", book.Author);
            Assert.Equal(1963, book.Year);
            Assert.Equal(633, book.Pages);
            Assert.Equal(string.Empty, book.Language);
            Assert.Equal(string.Empty, book.Publisher);
            Assert.Null(book.ISBN);
            Assert.Equal("https://covers.openlibrary.org/b/id/1047466-L.jpg", book.CoverUrl);
        }

        [Fact]
        public void Una_obra_con_un_solo_idioma_y_editorial_los_usa()
        {
            var doc = JToken.Parse("""
                {
                  "title": "Cuaderno de bitácora de \"Rayuela\"",
                  "author_name": ["Julio Cortázar"],
                  "publisher": ["Editorial Sudamericana"],
                  "language": ["spa"]
                }
                """);

            var book = BookApiService.ParseOpenLibraryDoc(doc);

            Assert.Equal("Español", book.Language);
            Assert.Equal("Editorial Sudamericana", book.Publisher);
        }
    }
}
