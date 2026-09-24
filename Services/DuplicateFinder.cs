using System.Collections.Generic;
using System.Linq;
using BookLibrary.Models;

namespace BookLibrary.Services
{
    // Busca posibles libros repetidos dentro de la biblioteca ya guardada. Dos libros son el mismo si:
    //   - tienen el mismo ISBN, aunque uno esté guardado como ISBN-10 y otro como ISBN-13 (el índice
    //     único de la base de datos no lo detecta, porque para ella son textos distintos), o
    //   - tienen el mismo título y autor (sin distinguir mayúsculas ni espacios de más).
    // Las coincidencias se encadenan: si A y B comparten ISBN y B y C título+autor, los tres forman un
    // grupo. La biblioteca y la lista de deseos se comparan por separado: tener el mismo libro en las
    // dos es un estado válido (lo quieres y aún no lo has pasado), no un duplicado.
    public static class DuplicateFinder
    {
        public static List<List<Book>> FindGroups(IReadOnlyList<Book> books)
        {
            var parent = Enumerable.Range(0, books.Count).ToArray();

            int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
            void Union(int a, int b) => parent[Find(a)] = Find(b);

            var firstByKey = new Dictionary<string, int>();
            for (int i = 0; i < books.Count; i++)
            {
                foreach (var key in KeysOf(books[i]))
                {
                    if (firstByKey.TryGetValue(key, out var other)) Union(i, other);
                    else firstByKey[key] = i;
                }
            }

            return Enumerable.Range(0, books.Count)
                .GroupBy(Find)
                .Where(g => g.Count() > 1)
                .Select(g => g.Select(i => books[i]).OrderBy(b => b.AddedDate).ToList())
                .ToList();
        }

        private static IEnumerable<string> KeysOf(Book book)
        {
            var scope = book.IsWishlist ? "W" : "L";

            var isbn = CanonicalIsbn(book.ISBN);
            if (isbn != null) yield return $"{scope}|I|{isbn}";

            var title = Normalize(book.Title);
            if (title.Length > 0) yield return $"{scope}|T|{title}|{Normalize(TextLists.Normalize(book.Author))}";
        }

        // ISBN-10 → ISBN-13 para que las dos formas del mismo libro den la misma clave
        internal static string? CanonicalIsbn(string? isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn)) return null;
            var normalized = BookApiService.NormalizeIsbn(isbn);
            return normalized.Length == 10 ? BookApiService.ConvertIsbn10To13(normalized) ?? normalized : normalized;
        }

        private static string Normalize(string text) =>
            string.Join(" ", text.ToLowerInvariant().Split(' ', System.StringSplitOptions.RemoveEmptyEntries));

        // Propuesta de cuál conservar en cada grupo: el que tiene más información (cubierta, ISBN,
        // datos tuyos como puntuación o estado...). A igualdad, el más antiguo.
        public static Book SuggestKeep(IEnumerable<Book> group) =>
            group.OrderByDescending(Completeness).ThenBy(b => b.AddedDate).First();

        private static int Completeness(Book b)
        {
            int score = 0;
            if (b.CoverData is { Length: > 0 }) score += 3;
            if (!string.IsNullOrEmpty(b.ISBN)) score += 2;
            if (b.Rating > 0) score += 2;
            if (b.ReadingStatus != ReadingStatus.Pendiente) score += 2;
            if (!string.IsNullOrWhiteSpace(b.Tags)) score++;
            if (!string.IsNullOrWhiteSpace(b.Notes)) score++;
            if (!string.IsNullOrWhiteSpace(b.Publisher)) score++;
            if (b.Year.HasValue) score++;
            if (b.Pages.HasValue) score++;
            if (!string.IsNullOrWhiteSpace(b.Genre)) score++;
            return score;
        }
    }
}
