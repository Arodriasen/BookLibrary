using BookLibrary.Models;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace BookLibrary.Services
{
    public class BookApiService
    {
        private static readonly HttpClient _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };

        static BookApiService()
        {
            _http.DefaultRequestHeaders.Add("User-Agent", "BookLibrary/1.0 (contact@booklibrary.app)");
        }

        // ── Punto de entrada principal ────────────────────────────────────────

        public async Task<Book?> SearchByIsbnAsync(string rawIsbn)
        {
            var isbn = NormalizeIsbn(rawIsbn);
            if (string.IsNullOrEmpty(isbn)) return null;

            var variants = GetIsbnVariants(isbn);

            // Probamos cada API en orden, con todas las variantes de ISBN
            foreach (var variant in variants)
            {
                var result = await SearchOpenLibraryBooksAsync(variant);
                if (result != null) return result;
            }

            foreach (var variant in variants)
            {
                var result = await SearchGoogleBooksAsync(variant);
                if (result != null) return result;
            }

            foreach (var variant in variants)
            {
                var result = await SearchOpenLibrarySearchAsync(variant);
                if (result != null) return result;
            }

            foreach (var variant in variants)
            {
                var result = await SearchCrossRefAsync(variant);
                if (result != null) return result;
            }

            foreach (var variant in variants)
            {
                var result = await SearchLocAsync(variant);
                if (result != null) return result;
            }

            foreach (var variant in variants)
            {
                var result = await SearchBritishLibraryAsync(variant);
                if (result != null)
                {
                    if (string.IsNullOrEmpty(result.CoverUrl))
                        result.CoverUrl = await TryGetCoverUrlAsync(variants);
                    return result;
                }
            }

            return null;
        }

        // Busca portada por ISBN en fuentes alternativas cuando la API principal no la tiene
        private async Task<string> TryGetCoverUrlAsync(List<string> variants)
        {
            foreach (var variant in variants)
            {
                // Open Library Covers API: funciona directamente con ISBN sin buscar el libro
                // Devuelve imagen 1px si no existe — comprobamos tamaño con HEAD
                foreach (var size in new[] { "L", "M" })
                {
                    try
                    {
                        var coverUrl = $"https://covers.openlibrary.org/b/isbn/{variant}-{size}.jpg";
                        var req = new HttpRequestMessage(HttpMethod.Head, coverUrl);
                        var resp = await _http.SendAsync(req);
                        var length = resp.Content.Headers.ContentLength ?? 0;
                        if (resp.IsSuccessStatusCode && length > 2000)
                            return coverUrl;
                    }
                    catch { }
                }
            }

            foreach (var variant in variants)
            {
                // Google Books solo para imagen
                try
                {
                    var url = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{variant}&maxResults=1&fields=items(volumeInfo/imageLinks)";
                    var response = await _http.GetStringAsync(url);
                    var json = JObject.Parse(response);
                    var imageLinks = json["items"]?[0]?["volumeInfo"]?["imageLinks"];
                    if (imageLinks != null)
                    {
                        var coverUrl = imageLinks["thumbnail"]?.ToString()
                                    ?? imageLinks["smallThumbnail"]?.ToString();
                        if (!string.IsNullOrEmpty(coverUrl))
                            return coverUrl.Replace("http://", "https://").Replace("&edge=curl", "");
                    }
                }
                catch { }
            }

            return string.Empty;
        }

        // ── Normalización y conversión ISBN ───────────────────────────────────

        public static string NormalizeIsbn(string raw)
        {
            return new string(raw.Where(c => char.IsDigit(c) || c == 'X' || c == 'x').ToArray()).ToUpper();
        }

        private static List<string> GetIsbnVariants(string isbn)
        {
            var variants = new List<string> { isbn };

            if (isbn.Length == 13)
            {
                var isbn10 = ConvertIsbn13To10(isbn);
                if (isbn10 != null) variants.Add(isbn10);
            }
            else if (isbn.Length == 10)
            {
                var isbn13 = ConvertIsbn10To13(isbn);
                if (isbn13 != null) variants.Add(isbn13);
            }

            return variants;
        }

        public static string? ConvertIsbn10To13(string isbn10)
        {
            if (isbn10.Length != 10) return null;
            var base12 = "978" + isbn10[..9];
            if (!base12.All(char.IsDigit)) return null;

            int sum = 0;
            for (int i = 0; i < 12; i++)
                sum += (base12[i] - '0') * (i % 2 == 0 ? 1 : 3);

            int check = (10 - (sum % 10)) % 10;
            return base12 + check;
        }

        public static string? ConvertIsbn13To10(string isbn13)
        {
            if (isbn13.Length != 13 || !isbn13.StartsWith("978")) return null;
            var base9 = isbn13[3..12];
            if (!base9.All(char.IsDigit)) return null;

            int sum = 0;
            for (int i = 0; i < 9; i++)
                sum += (base9[i] - '0') * (10 - i);

            int check = (11 - (sum % 11)) % 11;
            string checkChar = check == 10 ? "X" : check.ToString();
            return base9 + checkChar;
        }

        // ── API 1: Open Library Books API ─────────────────────────────────────

        private async Task<Book?> SearchOpenLibraryBooksAsync(string isbn)
        {
            try
            {
                var url = $"https://openlibrary.org/api/books?bibkeys=ISBN:{isbn}&format=json&jscmd=data";
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);
                var key = $"ISBN:{isbn}";
                if (!json.ContainsKey(key)) return null;

                var data = json[key]!;
                var book = new Book { ISBN = isbn };

                book.Title = data["title"]?.ToString() ?? string.Empty;

                var authors = data["authors"] as JArray;
                if (authors?.Count > 0)
                    book.Author = string.Join(", ", authors.Select(a => a["name"]?.ToString() ?? ""));

                var publishers = data["publishers"] as JArray;
                if (publishers?.Count > 0)
                    book.Publisher = publishers[0]["name"]?.ToString() ?? string.Empty;

                var publishDate = data["publish_date"]?.ToString() ?? "";
                book.Year = ExtractYear(publishDate);

                var covers = data["cover"];
                book.CoverUrl = covers?["large"]?.ToString()
                    ?? covers?["medium"]?.ToString()
                    ?? covers?["small"]?.ToString()
                    ?? string.Empty;

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch { return null; }
        }

        // ── API 2: Google Books ───────────────────────────────────────────────

        private async Task<Book?> SearchGoogleBooksAsync(string isbn)
        {
            try
            {
                var url = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{isbn}&maxResults=1";
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);

                if ((json["totalItems"]?.Value<int>() ?? 0) == 0) return null;

                var info = json["items"]![0]!["volumeInfo"]!;
                var book = new Book { ISBN = isbn };

                book.Title = info["title"]?.ToString() ?? string.Empty;

                var authors = info["authors"] as JArray;
                if (authors != null)
                    book.Author = string.Join(", ", authors.Select(a => a.ToString()));

                book.Publisher = info["publisher"]?.ToString() ?? string.Empty;
                book.Year = ExtractYear(info["publishedDate"]?.ToString() ?? "");

                var imageLinks = info["imageLinks"];
                book.CoverUrl = imageLinks?["thumbnail"]?.ToString()
                    ?? imageLinks?["smallThumbnail"]?.ToString()
                    ?? string.Empty;

                if (!string.IsNullOrEmpty(book.CoverUrl))
                    book.CoverUrl = book.CoverUrl.Replace("http://", "https://").Replace("&edge=curl", "");

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch { return null; }
        }

        // ── API 3: Open Library Search API (endpoint diferente) ───────────────

        private async Task<Book?> SearchOpenLibrarySearchAsync(string isbn)
        {
            try
            {
                var url = $"https://openlibrary.org/search.json?isbn={isbn}&limit=1";
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);

                var docs = json["docs"] as JArray;
                if (docs == null || docs.Count == 0) return null;

                var doc = docs[0]!;
                var book = new Book { ISBN = isbn };

                book.Title = doc["title"]?.ToString() ?? string.Empty;

                var authors = doc["author_name"] as JArray;
                if (authors != null)
                    book.Author = string.Join(", ", authors.Select(a => a.ToString()));

                var publishers = doc["publisher"] as JArray;
                if (publishers != null)
                    book.Publisher = publishers.FirstOrDefault()?.ToString() ?? string.Empty;

                book.Year = doc["first_publish_year"]?.Value<int?>();

                // Portada vía cover_i (cover ID de Open Library)
                var coverId = doc["cover_i"]?.Value<long?>();
                if (coverId.HasValue)
                    book.CoverUrl = $"https://covers.openlibrary.org/b/id/{coverId}-L.jpg";

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch { return null; }
        }

        // ── API 4: CrossRef ───────────────────────────────────────────────────

        private async Task<Book?> SearchCrossRefAsync(string isbn)
        {
            try
            {
                var url = $"https://api.crossref.org/works?filter=isbn:{isbn}&rows=1&select=title,author,publisher,published,ISBN";
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);

                var items = json["message"]?["items"] as JArray;
                if (items == null || items.Count == 0) return null;

                var item = items[0]!;
                var book = new Book { ISBN = isbn };

                var titles = item["title"] as JArray;
                book.Title = titles?.FirstOrDefault()?.ToString() ?? string.Empty;

                var authors = item["author"] as JArray;
                if (authors != null)
                {
                    var names = authors.Select(a =>
                    {
                        var given = a["given"]?.ToString() ?? "";
                        var family = a["family"]?.ToString() ?? "";
                        return $"{given} {family}".Trim();
                    }).Where(n => !string.IsNullOrEmpty(n));
                    book.Author = string.Join(", ", names);
                }

                book.Publisher = item["publisher"]?.ToString() ?? string.Empty;

                var dateParts = item["published"]?["date-parts"]?[0] as JArray;
                if (dateParts?.Count > 0)
                    book.Year = dateParts[0].Value<int?>();

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch { return null; }
        }

        // ── API 5: Library of Congress ────────────────────────────────────────

        private async Task<Book?> SearchLocAsync(string isbn)
        {
            try
            {
                var url = $"https://www.loc.gov/books/?q={isbn}&fo=json";
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);

                var results = json["results"] as JArray;
                if (results == null || results.Count == 0) return null;

                var item = results[0]!;
                var book = new Book { ISBN = isbn };

                book.Title = item["title"]?.ToString()?.Trim() ?? string.Empty;

                var contributors = item["contributors"] as JArray;
                if (contributors != null)
                    book.Author = string.Join(", ", contributors.Select(c =>
                        c["label"]?.ToString() ?? "").Where(s => !string.IsNullOrEmpty(s)));

                book.Publisher = (item["item"]?["publisher_or_manufacturer"] as JArray)
                    ?.FirstOrDefault()?.ToString() ?? string.Empty;

                book.Year = ExtractYear(item["date"]?.ToString() ?? "");

                var image = item["image_url"] as JArray;
                book.CoverUrl = image?.FirstOrDefault()?.ToString() ?? string.Empty;

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch { return null; }
        }

        // ── API 6: British Library (British National Bibliography) ────────────
        // Protocolo SRU — devuelve XML con Dublin Core
        // Catálogo oficial de todos los libros publicados en UK e Irlanda

        private async Task<Book?> SearchBritishLibraryAsync(string isbn)
        {
            try
            {
                var url = $"http://sru.bl.uk/sru/BNB?operation=searchRetrieve&version=1.1" +
                          $"&query=dc.identifier%3D{isbn}&maximumRecords=1&recordSchema=dc";

                var response = await _http.GetStringAsync(url);
                var doc = XDocument.Parse(response);

                XNamespace srw = "http://www.loc.gov/zing/srw/";
                XNamespace dc  = "http://purl.org/dc/elements/1.1/";

                var total = doc.Descendants(srw + "numberOfRecords").FirstOrDefault()?.Value;
                if (total == null || total == "0") return null;

                var recordData = doc.Descendants(srw + "recordData").FirstOrDefault();
                if (recordData == null) return null;

                var book = new Book { ISBN = isbn };

                book.Title = recordData.Descendants(dc + "title").FirstOrDefault()?.Value?.Trim()
                             ?? string.Empty;

                var creators = recordData.Descendants(dc + "creator")
                    .Select(e => e.Value.Trim())
                    .Where(s => !string.IsNullOrEmpty(s));
                book.Author = string.Join(", ", creators);

                book.Publisher = recordData.Descendants(dc + "publisher").FirstOrDefault()?.Value?.Trim()
                                 ?? string.Empty;

                book.Year = ExtractYear(
                    recordData.Descendants(dc + "date").FirstOrDefault()?.Value ?? "");

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch { return null; }
        }

        // ── Descarga de portada ───────────────────────────────────────────────

        public async Task<byte[]?> DownloadCoverAsync(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            try { return await _http.GetByteArrayAsync(url); }
            catch { return null; }
        }

        // ── Utilidades ────────────────────────────────────────────────────────

        private static int? ExtractYear(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var digits = new string(text.Where(char.IsDigit).ToArray());
            for (int i = 0; i <= digits.Length - 4; i++)
            {
                if (int.TryParse(digits.Substring(i, 4), out int y) && y >= 1450 && y <= DateTime.Now.Year + 1)
                    return y;
            }
            return null;
        }
    }
}
