using BookLibrary.Models;
using BookLibrary.Services;

namespace BookLibrary.Tests
{
    public class ExportServiceTests : IDisposable
    {
        private readonly string _csvPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.csv");

        public void Dispose()
        {
            if (File.Exists(_csvPath)) File.Delete(_csvPath);
        }

        [Fact]
        public void ExportToCsv_escribe_cabecera_y_escapa_las_comillas()
        {
            var books = new[]
            {
                new Book
                {
                    Title = "El \"gran\" libro",
                    Author = "Autora",
                    ISBN = "8437604947",
                    Publisher = "Editorial",
                    Year = 2001,
                    AddedDate = new DateTime(2026, 9, 24)
                }
            };

            new ExportService().ExportToCsv(books, _csvPath);

            var lines = File.ReadAllLines(_csvPath);
            Assert.Equal("sep=;", lines[0]);
            Assert.Equal("ISBN;Título;Autor;Editorial;Año;Notas;Fecha Añadido", lines[1]);
            Assert.Equal("\"8437604947\";\"El \"\"gran\"\" libro\";\"Autora\";\"Editorial\";\"2001\";\"\";\"24/09/2026\"", lines[2]);
        }
    }
}
