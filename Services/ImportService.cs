using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BookLibrary.Models;
using ClosedXML.Excel;

namespace BookLibrary.Services
{
    public enum ImportItemStatus { Nuevo, YaExiste, DuplicadoEnArchivo }

    // Lee un CSV (separado por ";", mismo formato que ExportService) o un Excel (.xlsx) con una
    // fila de cabecera. Qué columna del archivo corresponde a qué campo lo decide el usuario en
    // ImportColumnMappingDialog, con una sugerencia automática por nombre de cabecera
    // (GuessMapping) como punto de partida: así funciona igual con archivos exportados por esta
    // misma app que con listas hechas a mano o sacadas de otras apps. Única columna obligatoria: "Título".
    public class ImportService
    {
        // Clave interna (= cabecera que escribe ExportService, en minúsculas), etiqueta visible,
        // y si es obligatorio para poder importar la fila.
        public static readonly (string Key, string Label, bool Required)[] Fields =
        {
            ("isbn", "ISBN", false),
            ("título", "Título", true),
            ("autor", "Autor", false),
            ("editorial", "Editorial", false),
            ("año", "Año", false),
            ("género", "Género", false),
            ("páginas", "Páginas", false),
            ("idioma", "Idioma", false),
            ("ubicación", "Ubicación", false),
            ("etiquetas", "Etiquetas", false),
            ("estado", "Estado", false),
            ("puntuación", "Puntuación", false),
            ("prestado a", "Prestado a", false),
            ("lista de deseos", "Lista de deseos", false),
            ("notas", "Notas", false),
        };

        public List<string> ReadHeaders(string filePath)
        {
            return IsCsv(filePath) ? ReadCsvHeaders(filePath) : ReadExcelHeaders(filePath);
        }

        private static bool IsCsv(string filePath) =>
            Path.GetExtension(filePath).Equals(".csv", StringComparison.OrdinalIgnoreCase);

        private static List<string> ReadCsvHeaders(string filePath)
        {
            var lines = File.ReadAllLines(filePath, Encoding.UTF8);
            if (lines.Length == 0) return new List<string>();

            int start = lines[0].TrimStart().StartsWith("sep=", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            return start < lines.Length ? SplitCsvLine(lines[start]) : new List<string>();
        }

        private static List<string> ReadExcelHeaders(string filePath)
        {
            using var workbook = new XLWorkbook(filePath);
            var sheet = workbook.Worksheets.First();

            var lastCol = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
            var headers = new List<string>();
            for (int col = 1; col <= lastCol; col++)
                headers.Add(sheet.Cell(1, col).GetString());
            return headers;
        }

        // Sugerencia automática: empareja las cabeceras cuyo texto coincide (sin mayúsculas) con
        // una de las claves reconocidas. El usuario la confirma o corrige antes de importar nada.
        public static Dictionary<string, int> GuessMapping(List<string> headers)
        {
            var map = new Dictionary<string, int>();
            for (int i = 0; i < headers.Count; i++)
            {
                var key = headers[i].Trim().ToLowerInvariant();
                if (Fields.Any(f => f.Key == key) && !map.ContainsKey(key))
                    map[key] = i;
            }
            return map;
        }

        // mapping: clave de campo (p. ej. "título") -> índice de columna en el archivo (0-based).
        // Los campos ausentes del diccionario se dejan vacíos.
        public List<Book> ParseFile(string filePath, Dictionary<string, int> mapping)
        {
            if (!mapping.ContainsKey("título")) return new List<Book>();
            return IsCsv(filePath) ? ParseCsv(filePath, mapping) : ParseExcel(filePath, mapping);
        }

        private static List<Book> ParseCsv(string filePath, Dictionary<string, int> mapping)
        {
            var result = new List<Book>();
            var lines = File.ReadAllLines(filePath, Encoding.UTF8);
            if (lines.Length == 0) return result;

            int start = lines[0].TrimStart().StartsWith("sep=", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            for (int i = start + 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var fields = SplitCsvLine(lines[i]);
                var book = BuildBook(key => mapping.TryGetValue(key, out var idx) && idx < fields.Count ? fields[idx] : null);
                if (book != null) result.Add(book);
            }

            return result;
        }

        private static List<Book> ParseExcel(string filePath, Dictionary<string, int> mapping)
        {
            var result = new List<Book>();
            using var workbook = new XLWorkbook(filePath);
            var sheet = workbook.Worksheets.First();

            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
            for (int row = 2; row <= lastRow; row++)
            {
                int currentRow = row;
                var book = BuildBook(key =>
                    mapping.TryGetValue(key, out var col) ? sheet.Cell(currentRow, col + 1).GetString() : null);
                if (book != null) result.Add(book);
            }

            return result;
        }

        // ── Construcción de un Book a partir de un lector de campos por clave ──

        private static Book? BuildBook(Func<string, string?> field)
        {
            var title = field("título")?.Trim();
            if (string.IsNullOrWhiteSpace(title)) return null;

            var isbn = BookApiService.NormalizeIsbn(field("isbn") ?? string.Empty);
            var loanedTo = field("prestado a")?.Trim() ?? string.Empty;
            var status = ParseStatus(field("estado"));

            return new Book
            {
                Title = title,
                ISBN = isbn.Length == 0 ? null : isbn,
                Author = field("autor")?.Trim() ?? string.Empty,
                Publisher = field("editorial")?.Trim() ?? string.Empty,
                Year = int.TryParse(field("año"), out var y) && y >= 1450 && y <= 2100 ? y : null,
                Genre = field("género")?.Trim() ?? string.Empty,
                Pages = int.TryParse(field("páginas"), out var p) && p > 0 ? p : null,
                Language = field("idioma")?.Trim() ?? string.Empty,
                Location = field("ubicación")?.Trim() ?? string.Empty,
                Tags = field("etiquetas")?.Trim() ?? string.Empty,
                ReadingStatus = status,
                FinishedDate = null,
                Rating = ParseRating(field("puntuación")),
                LoanedTo = loanedTo,
                LoanedDate = loanedTo.Length > 0 ? DateTime.Today : null,
                IsWishlist = ParseYesNo(field("lista de deseos")),
                Notes = field("notas")?.Trim() ?? string.Empty
            };
        }

        // Acepta el texto de la app ("Leído") y variantes habituales de listas hechas a mano
        private static ReadingStatus ParseStatus(string? text)
        {
            var v = text?.Trim().ToLowerInvariant() ?? string.Empty;
            return v switch
            {
                "leído" or "leido" or "sí" or "si" or "x" => ReadingStatus.Leido,
                "leyendo" => ReadingStatus.Leyendo,
                _ => ReadingStatus.Pendiente
            };
        }

        // Número (0-5) o estrellas ("★★★")
        private static int ParseRating(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            if (int.TryParse(text, out var r)) return r is >= 0 and <= 5 ? r : 0;
            var stars = text.Count(c => c == '★');
            return stars is >= 1 and <= 5 ? stars : 0;
        }

        private static bool ParseYesNo(string? text)
        {
            var v = text?.Trim().ToLowerInvariant() ?? string.Empty;
            return v is "sí" or "si" or "yes" or "1" or "true" or "x";
        }

        // ── Vista previa: clasifica cada fila del archivo antes de importar nada ───────────
        // "Ya existe" compara por ISBN contra la biblioteca actual, o por título+autor cuando la
        // fila no trae ISBN. "Duplicado en el archivo" detecta repeticiones dentro del propio archivo.
        public static List<(Book Book, ImportItemStatus Status)> BuildPreview(List<Book> parsed, List<Book> existing)
        {
            var existingIsbns = new HashSet<string>(existing.Where(b => !string.IsNullOrEmpty(b.ISBN)).Select(b => b.ISBN!));
            var existingTitleKeys = new HashSet<string>(existing.Select(b => TitleKey(b.Title, b.Author)));

            var seenIsbns = new HashSet<string>();
            var seenTitleKeys = new HashSet<string>();

            var result = new List<(Book, ImportItemStatus)>();
            foreach (var book in parsed)
            {
                ImportItemStatus status;
                if (!string.IsNullOrEmpty(book.ISBN))
                {
                    status = existingIsbns.Contains(book.ISBN) ? ImportItemStatus.YaExiste
                           : seenIsbns.Add(book.ISBN) ? ImportItemStatus.Nuevo
                           : ImportItemStatus.DuplicadoEnArchivo;
                }
                else
                {
                    var key = TitleKey(book.Title, book.Author);
                    status = existingTitleKeys.Contains(key) ? ImportItemStatus.YaExiste
                           : seenTitleKeys.Add(key) ? ImportItemStatus.Nuevo
                           : ImportItemStatus.DuplicadoEnArchivo;
                }
                result.Add((book, status));
            }
            return result;
        }

        private static string TitleKey(string title, string author) =>
            $"{title.Trim().ToLowerInvariant()}|{author.Trim().ToLowerInvariant()}";

        // ── CSV: separado por ";", con comillas dobles para escapar (mismo formato que ExportService) ──

        private static List<string> SplitCsvLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else current.Append(c);
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == ';') { fields.Add(current.ToString()); current.Clear(); }
                    else current.Append(c);
                }
            }
            fields.Add(current.ToString());
            return fields;
        }
    }
}
