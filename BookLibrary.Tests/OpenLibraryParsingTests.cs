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

        // Los resultados de buscar por título/autor salen del más nuevo al más antiguo; sin año,
        // al final; y a igualdad de año se respeta el orden de relevancia de la API
        [Fact]
        public void NewestFirst_ordena_del_mas_nuevo_al_mas_antiguo_y_deja_sin_año_al_final()
        {
            var ordered = BookApiService.NewestFirst(new[]
            {
                new Models.Book { Title = "Sin año" },
                new Models.Book { Title = "1963", Year = 1963 },
                new Models.Book { Title = "2019 (más relevante)", Year = 2019 },
                new Models.Book { Title = "2019 (menos relevante)", Year = 2019 },
                new Models.Book { Title = "2004", Year = 2004 }
            });

            Assert.Equal(new[] { "2019 (más relevante)", "2019 (menos relevante)", "2004", "1963", "Sin año" },
                ordered.Select(b => b.Title));
        }
    }
}
