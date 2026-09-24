using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BookLibrary.Models;
using BookLibrary.ViewModels;
using ClosedXML.Excel;

namespace BookLibrary.Services
{
    // Las cabeceras coinciden con las claves de ImportService.Fields, así que un archivo exportado
    // desde la app se vuelve a importar sin tener que emparejar columnas a mano.
    public class ExportService
    {
        private const int CoverWidthPx = 60;
        private const int CoverHeightPx = 90;

        private static readonly string[] DataHeaders =
        {
            "ISBN", "Título", "Autor", "Editorial", "Año", "Género", "Páginas", "Idioma", "Ubicación",
            "Etiquetas", "Estado", "Puntuación", "Prestado a", "Lista de deseos", "Notas", "Fecha Añadido"
        };

        private static string[] DataRow(Book b) => new[]
        {
            b.ISBN ?? string.Empty,
            b.Title,
            b.Author,
            b.Publisher,
            b.Year?.ToString() ?? string.Empty,
            b.Genre,
            b.Pages?.ToString() ?? string.Empty,
            b.Language,
            b.Location,
            b.Tags,
            ReadingStatusLabels.ToText(b.ReadingStatus),
            b.Rating > 0 ? b.Rating.ToString() : string.Empty,
            b.LoanedTo,
            b.IsWishlist ? "Sí" : string.Empty,
            b.Notes,
            b.AddedDate.ToString("dd/MM/yyyy")
        };

        public void ExportToExcel(IEnumerable<Book> books, string filePath)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Biblioteca");

            // La cubierta va en la primera columna (imagen); el resto son datos importables
            sheet.Cell(1, 1).Value = "Cubierta";
            for (int i = 0; i < DataHeaders.Length; i++)
                sheet.Cell(1, i + 2).Value = DataHeaders[i];
            sheet.Row(1).Style.Font.Bold = true;

            int row = 2;
            foreach (var b in books)
            {
                var values = DataRow(b);
                for (int i = 0; i < values.Length; i++)
                {
                    // Texto explícito: sin esto Excel convierte ISBN y años en números
                    // (y un ISBN-10 terminado en X o con ceros a la izquierda se estropearía)
                    sheet.Cell(row, i + 2).SetValue(values[i]);
                }

                sheet.Row(row).Height = CoverHeightPx * 0.75;
                if (b.CoverData is { Length: > 0 })
                {
                    try
                    {
                        using var stream = new MemoryStream(b.CoverData);
                        sheet.AddPicture(stream)
                            .MoveTo(sheet.Cell(row, 1))
                            .WithSize(CoverWidthPx, CoverHeightPx);
                    }
                    catch (ArgumentException)
                    {
                        // Formato de imagen no reconocido: se omite la portada de este libro.
                    }
                }

                row++;
            }

            sheet.Column(1).Width = 9;
            sheet.Columns(2, DataHeaders.Length + 1).AdjustToContents();
            workbook.SaveAs(filePath);
        }

        public void ExportToCsv(IEnumerable<Book> books, string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("sep=;");
            sb.AppendLine(string.Join(";", DataHeaders));

            foreach (var b in books)
                sb.AppendLine(string.Join(";", Array.ConvertAll(DataRow(b), v => $"\"{Escape(v)}\"")));

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        // Los saltos de línea (p. ej. en las notas) se cambian por espacios: el CSV es una fila por
        // línea y ImportService lo lee así, de modo que un salto partiría el libro en dos filas.
        private static string Escape(string? value)
        {
            return value?.Replace("\"", "\"\"").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ') ?? string.Empty;
        }
    }
}
