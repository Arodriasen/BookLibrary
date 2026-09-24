using BookLibrary.Models;
using BookLibrary.Services;

namespace BookLibrary.Tests
{
    public class ExportServiceTests : IDisposable
    {
        private readonly string _csvPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.csv");
        private readonly string _xlsxPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xlsx");

        public void Dispose()
        {
            if (File.Exists(_csvPath)) File.Delete(_csvPath);
            if (File.Exists(_xlsxPath)) File.Delete(_xlsxPath);
        }

        private static Book SampleBook() => new()
        {
            Title = "El \"gran\" libro",
            Author = "Autora",
            ISBN = "080442957X",
            Publisher = "Editorial",
            Year = 2001,
            Genre = "Novela, Ficción",
            Pages = 320,
            Language = "Español",
            Location = "Salón",
            Tags = "favorito, firmado",
            ReadingStatus = ReadingStatus.Leido,
            Rating = 4,
            LoanedTo = "Ana",
            IsWishlist = true,
            Notes = "Primera línea\nsegunda línea",
            AddedDate = new DateTime(2026, 9, 24)
        };

        [Fact]
        public void ExportToCsv_escribe_cabecera_y_escapa_comillas_y_saltos_de_linea()
        {
            new ExportService().ExportToCsv(new[] { SampleBook() }, _csvPath);

            var lines = File.ReadAllLines(_csvPath);
            Assert.Equal(3, lines.Length); // el salto de línea de las notas no parte la fila
            Assert.Equal("sep=;", lines[0]);
            Assert.Equal("ISBN;Título;Autor;Editorial;Año;Género;Páginas;Idioma;Ubicación;Etiquetas;Estado;Puntuación;Prestado a;Lista de deseos;Notas;Fecha Añadido", lines[1]);
            Assert.Equal("\"080442957X\";\"El \"\"gran\"\" libro\";\"Autora\";\"Editorial\";\"2001\";\"Novela, Ficción\";\"320\";\"Español\";\"Salón\";\"favorito, firmado\";\"Leído\";\"4\";\"Ana\";\"Sí\";\"Primera línea segunda línea\";\"24/09/2026\"", lines[2]);
        }

        // Lo que exporta la app se tiene que poder volver a importar sin tocar nada
        [Theory]
        [InlineData("csv")]
        [InlineData("xlsx")]
        public void Lo_exportado_se_vuelve_a_importar_igual(string format)
        {
            var path = format == "csv" ? _csvPath : _xlsxPath;
            var exporter = new ExportService();
            if (format == "csv") exporter.ExportToCsv(new[] { SampleBook() }, path);
            else exporter.ExportToExcel(new[] { SampleBook() }, path);

            var importer = new ImportService();
            var mapping = ImportService.GuessMapping(importer.ReadHeaders(path));
            var book = Assert.Single(importer.ParseFile(path, mapping));

            Assert.Equal(ImportService.Fields.Length, mapping.Count); // todas las columnas reconocidas solas
            Assert.Equal("080442957X", book.ISBN);
            Assert.Equal("El \"gran\" libro", book.Title);
            Assert.Equal("Autora", book.Author);
            Assert.Equal(2001, book.Year);
            Assert.Equal("Novela, Ficción", book.Genre);
            Assert.Equal(320, book.Pages);
            Assert.Equal("Español", book.Language);
            Assert.Equal("Salón", book.Location);
            Assert.Equal("favorito, firmado", book.Tags);
            Assert.Equal(ReadingStatus.Leido, book.ReadingStatus);
            Assert.Equal(4, book.Rating);
            Assert.Equal("Ana", book.LoanedTo);
            Assert.True(book.IsWishlist);
        }
    }
}
