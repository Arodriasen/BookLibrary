using BookLibrary.Models;
using BookLibrary.Services;

namespace BookLibrary.Tests
{
    public class ImportServiceTests : IDisposable
    {
        private readonly string _csvPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.csv");

        public void Dispose()
        {
            if (File.Exists(_csvPath)) File.Delete(_csvPath);
        }

        private List<Book> ParseCsv(params string[] lines)
        {
            File.WriteAllLines(_csvPath, lines);
            var importer = new ImportService();
            return importer.ParseFile(_csvPath, ImportService.GuessMapping(importer.ReadHeaders(_csvPath)));
        }

        [Fact]
        public void GuessMapping_reconoce_cabeceras_sin_importar_mayusculas_ni_espacios()
        {
            var mapping = ImportService.GuessMapping(new List<string> { " TÍTULO ", "Autor", "Columna rara", "isbn" });

            Assert.Equal(0, mapping["título"]);
            Assert.Equal(1, mapping["autor"]);
            Assert.Equal(3, mapping["isbn"]);
            Assert.Equal(3, mapping.Count);
        }

        [Fact]
        public void ParseFile_lista_hecha_a_mano_con_variantes()
        {
            var books = ParseCsv(
                "Título;Autor;ISBN;Estado;Puntuación;Lista de deseos",
                "Rayuela;Cortázar;978-84-376-0494-7;x;★★★;",
                "Ficciones;Borges;;leyendo;5;sí",
                ";Sin título;;;;");

            Assert.Equal(2, books.Count); // la fila sin título se descarta

            Assert.Equal("9788437604947", books[0].ISBN); // ISBN normalizado
            Assert.Equal(ReadingStatus.Leido, books[0].ReadingStatus);
            Assert.Equal(3, books[0].Rating);
            Assert.False(books[0].IsWishlist);

            Assert.Null(books[1].ISBN);
            Assert.Equal(ReadingStatus.Leyendo, books[1].ReadingStatus);
            Assert.Equal(5, books[1].Rating);
            Assert.True(books[1].IsWishlist);
        }

        [Fact]
        public void ParseFile_sin_columna_de_titulo_no_devuelve_nada()
        {
            File.WriteAllLines(_csvPath, new[] { "Autor;ISBN", "Cortázar;123" });
            var importer = new ImportService();

            Assert.Empty(importer.ParseFile(_csvPath, ImportService.GuessMapping(importer.ReadHeaders(_csvPath))));
        }

        [Fact]
        public void ParseFile_con_prestamo_pone_la_fecha_de_hoy()
        {
            var book = Assert.Single(ParseCsv("Título;Prestado a", "Rayuela;Ana"));

            Assert.Equal("Ana", book.LoanedTo);
            Assert.Equal(DateTime.Today, book.LoanedDate);
        }

        [Fact]
        public void BuildPreview_clasifica_nuevos_existentes_y_duplicados_en_el_archivo()
        {
            var existing = new List<Book>
            {
                new() { Title = "Rayuela", Author = "Cortázar", ISBN = "9788437604947" },
                new() { Title = "Ficciones", Author = "Borges" }
            };
            var parsed = new List<Book>
            {
                new() { Title = "Rayuela (otra)", ISBN = "9788437604947" },   // ISBN ya existe
                new() { Title = "ficciones ", Author = "BORGES" },            // título+autor ya existe
                new() { Title = "El Aleph", Author = "Borges", ISBN = "111" }, // nuevo
                new() { Title = "El Aleph", Author = "Borges", ISBN = "111" }  // repetido en el archivo
            };

            var statuses = ImportService.BuildPreview(parsed, existing).Select(p => p.Status).ToList();

            Assert.Equal(new[]
            {
                ImportItemStatus.YaExiste,
                ImportItemStatus.YaExiste,
                ImportItemStatus.Nuevo,
                ImportItemStatus.DuplicadoEnArchivo
            }, statuses);
        }
    }
}
