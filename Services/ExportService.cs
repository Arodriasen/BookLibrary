using BookLibrary.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ClosedXML.Excel;

namespace BookLibrary.Services
{
    public class ExportService
    {
        private const int CoverWidthPx = 60;
        private const int CoverHeightPx = 90;

        public void ExportToExcel(IEnumerable<Book> books, string filePath)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Biblioteca");

            string[] headers = { "Título", "Autor", "ISBN", "Cubierta", "Año", "Editorial", "Notas", "Fecha Añadido" };
            for (int col = 0; col < headers.Length; col++)
            {
                sheet.Cell(1, col + 1).Value = headers[col];
                sheet.Cell(1, col + 1).Style.Font.Bold = true;
            }

            int row = 2;
            foreach (var b in books)
            {
                sheet.Cell(row, 1).Value = b.Title;
                sheet.Cell(row, 2).Value = b.Author;
                sheet.Cell(row, 3).Value = b.ISBN ?? string.Empty;
                if (b.Year.HasValue)
                    sheet.Cell(row, 5).Value = b.Year.Value;
                sheet.Cell(row, 6).Value = b.Publisher;
                sheet.Cell(row, 7).Value = b.Notes;
                sheet.Cell(row, 8).Value = b.AddedDate.ToString("dd/MM/yyyy");

                sheet.Row(row).Height = CoverHeightPx * 0.75;
                if (b.CoverData is { Length: > 0 })
                {
                    try
                    {
                        using var stream = new MemoryStream(b.CoverData);
                        sheet.AddPicture(stream)
                            .MoveTo(sheet.Cell(row, 4))
                            .WithSize(CoverWidthPx, CoverHeightPx);
                    }
                    catch (ArgumentException)
                    {
                        // Formato de imagen no reconocido: se omite la portada de este libro.
                    }
                }

                row++;
            }

            sheet.Column(4).Width = 9;
            sheet.Columns("1:3,5:8").AdjustToContents();
            workbook.SaveAs(filePath);
        }

        public void ExportToCsv(IEnumerable<Book> books, string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("sep=;");
            sb.AppendLine("ISBN;Título;Autor;Editorial;Año;Notas;Fecha Añadido");

            foreach (var b in books)
            {
                sb.AppendLine($"\"{Escape(b.ISBN)}\";\"{Escape(b.Title)}\";\"{Escape(b.Author)}\";\"{Escape(b.Publisher)}\";\"{Escape(b.Year?.ToString())}\";\"{Escape(b.Notes)}\";\"{b.AddedDate:dd/MM/yyyy}\"");
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        private static string Escape(string? value)
        {
            return value?.Replace("\"", "\"\"") ?? string.Empty;
        }
    }
}
