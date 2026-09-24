using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;
using BookLibrary.Models;
using Newtonsoft.Json.Linq;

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

        // ── Google Books: clave de API opcional ──────────────────────────────
        // Sin clave, Google Books usa una cuota diaria compartida por todos los que llaman sin
        // clave, y suele estar agotada (responde 429). Con una clave propia (gratuita, se configura
        // en Ajustes) la cuota es la tuya. Sin clave la app funciona igual: si Google falla, se
        // pasa a la siguiente fuente.
        private const string GoogleBooksBaseUrl = "https://www.googleapis.com/books/v1/volumes?";
        private string _googleApiKey;

        public BookApiService(string googleApiKey = "")
        {
            _googleApiKey = googleApiKey.Trim();
        }

        // Se llama al guardar Ajustes: la clave nueva se usa desde ya, sin reiniciar la app
        public void UpdateGoogleApiKey(string googleApiKey) => _googleApiKey = googleApiKey.Trim();

        public bool HasGoogleApiKey => _googleApiKey.Length > 0;

        private string GoogleUrl(string query) => BuildGoogleUrl(query, _googleApiKey);

        internal static string BuildGoogleUrl(string query, string apiKey) =>
            apiKey.Length > 0
                ? $"{GoogleBooksBaseUrl}{query}&key={Uri.EscapeDataString(apiKey)}"
                : $"{GoogleBooksBaseUrl}{query}";

        // Prueba una clave (la escrita en Ajustes, aún sin guardar) con una búsqueda real y
        // devuelve un mensaje claro de qué pasa: los errores de Google son poco descriptivos.
        public static async Task<(bool Ok, string Message)> TestGoogleApiKeyAsync(string apiKey)
        {
            apiKey = apiKey.Trim();
            if (apiKey.Length == 0) return (false, "Escribe una clave para probarla.");

            try
            {
                using var response = await _http.GetAsync(BuildGoogleUrl("q=isbn:9780306406157&maxResults=1", apiKey));
                var body = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                    return (true, "La clave funciona correctamente.");

                return (int)response.StatusCode switch
                {
                    400 when body.Contains("API key not valid") =>
                        (false, "Google dice que la clave no es válida. Revisa que la has copiado entera."),
                    403 when body.Contains("SERVICE_DISABLED") || body.Contains("has not been used") =>
                        (false, "La clave es válida, pero tu proyecto de Google Cloud no tiene activada la \"Books API\". Actívala en la consola de Google Cloud y vuelve a probar."),
                    403 => (false, "Google rechaza la clave (403). Revisa en la consola de Google Cloud que no tenga restricciones que impidan usarla desde esta app."),
                    429 => (false, "La clave funciona, pero se ha agotado su cuota por hoy. Prueba mañana."),
                    _ => (false, $"Google ha respondido con un error ({(int)response.StatusCode}). Inténtalo de nuevo más tarde.")
                };
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Probar la clave de Google Books", ex);
                return (false, "No se ha podido contactar con Google. Revisa tu conexión a internet.");
            }
        }

        // ── Punto de entrada principal ────────────────────────────────────────

        public async Task<Book?> SearchByIsbnAsync(string rawIsbn) =>
            CleanLists(await SearchByIsbnInAllSourcesAsync(rawIsbn));

        // Autores y géneros tal como llegan de las APIs pueden traer repetidos ("Novela, novela") o
        // comas sin espacio: se normalizan aquí para que la alta rápida (que guarda el resultado sin
        // pasar por el diálogo) los guarde igual de limpios que el diálogo (ver TextLists)
        private static Book? CleanLists(Book? book)
        {
            if (book == null) return null;
            book.Author = TextLists.Normalize(book.Author);
            book.Genre = TextLists.Normalize(book.Genre);
            return book;
        }

        private async Task<Book?> SearchByIsbnInAllSourcesAsync(string rawIsbn)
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
                    catch (Exception ex) { LoggingService.LogError($"Portada en Open Library (ISBN {variant})", ex); }
                }
            }

            foreach (var variant in variants)
            {
                // Google Books solo para imagen
                try
                {
                    var url = GoogleUrl($"q=isbn:{variant}&maxResults=1&fields=items(volumeInfo/imageLinks)");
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
                catch (Exception ex) { LoggingService.LogError($"Portada en Google Books (ISBN {variant})", ex); }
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

                book.Pages = data["number_of_pages"]?.Value<int?>();

                // Las materias de Open Library son muy granulares: solo las dos primeras como género
                var subjects = data["subjects"] as JArray;
                if (subjects?.Count > 0)
                    book.Genre = string.Join(", ", subjects.Take(2).Select(s => s["name"]?.ToString()).Where(s => !string.IsNullOrWhiteSpace(s)));

                var covers = data["cover"];
                book.CoverUrl = covers?["large"]?.ToString()
                    ?? covers?["medium"]?.ToString()
                    ?? covers?["small"]?.ToString()
                    ?? string.Empty;

                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch (Exception ex) { LoggingService.LogError($"Open Library Books (ISBN {isbn})", ex); return null; }
        }

        // ── API 2: Google Books ───────────────────────────────────────────────

        private async Task<Book?> SearchGoogleBooksAsync(string isbn)
        {
            try
            {
                var url = GoogleUrl($"q=isbn:{isbn}&maxResults=1");
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);

                if ((json["totalItems"]?.Value<int>() ?? 0) == 0) return null;

                var book = ParseGoogleVolume(json["items"]![0]!["volumeInfo"]!);
                book.ISBN = isbn;
                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch (Exception ex) { LoggingService.LogError($"Google Books (ISBN {isbn})", ex); return null; }
        }

        // Común a la búsqueda por ISBN y a la búsqueda por título/autor
        private static Book ParseGoogleVolume(JToken info)
        {
            var book = new Book { Title = info["title"]?.ToString() ?? string.Empty };

            var authors = info["authors"] as JArray;
            if (authors != null)
                book.Author = string.Join(", ", authors.Select(a => a.ToString()));

            book.Publisher = info["publisher"]?.ToString() ?? string.Empty;
            book.Year = ExtractYear(info["publishedDate"]?.ToString() ?? "");
            book.Pages = info["pageCount"]?.Value<int?>() is > 0 and var pages ? pages : null;
            book.Language = LanguageName(info["language"]?.ToString());

            var categories = info["categories"] as JArray;
            if (categories != null)
                book.Genre = string.Join(", ", categories.Select(c => c.ToString()));

            // ISBN-13 preferido; si no hay, el ISBN-10
            var identifiers = info["industryIdentifiers"] as JArray;
            book.ISBN = identifiers?.FirstOrDefault(i => i["type"]?.ToString() == "ISBN_13")?["identifier"]?.ToString()
                     ?? identifiers?.FirstOrDefault(i => i["type"]?.ToString() == "ISBN_10")?["identifier"]?.ToString();

            var imageLinks = info["imageLinks"];
            book.CoverUrl = imageLinks?["thumbnail"]?.ToString()
                ?? imageLinks?["smallThumbnail"]?.ToString()
                ?? string.Empty;

            if (!string.IsNullOrEmpty(book.CoverUrl))
                book.CoverUrl = book.CoverUrl.Replace("http://", "https://").Replace("&edge=curl", "");

            return book;
        }

        // ── Búsqueda por título y/o autor (cuando el ISBN no da resultado o no se tiene) ────

        // Devuelve varios candidatos para que el usuario elija el correcto. Google Books primero
        // (datos más completos, incluidas cubiertas); si no encuentra nada, Open Library.
        public async Task<List<Book>> SearchByTextAsync(string title, string author)
        {
            title = title.Trim();
            author = author.Trim();
            if (title.Length == 0 && author.Length == 0) return new List<Book>();

            var results = await SearchGoogleByTextAsync(title, author);
            if (results.Count == 0)
                results = await SearchOpenLibraryByTextAsync(title, author);

            return NewestFirst(results.Select(b => CleanLists(b)!));
        }

        // Del más nuevo al más antiguo (lo habitual es buscar la edición que tienes, casi siempre
        // reciente); los que no tienen año, al final. OrderBy es estable: a igualdad de año se
        // conserva el orden de relevancia que devuelve la API.
        internal static List<Book> NewestFirst(IEnumerable<Book> books) =>
            books.OrderByDescending(b => b.Year ?? int.MinValue).ToList();

        private async Task<List<Book>> SearchGoogleByTextAsync(string title, string author)
        {
            try
            {
                var terms = new List<string>();
                if (title.Length > 0) terms.Add($"intitle:{title}");
                if (author.Length > 0) terms.Add($"inauthor:{author}");

                var url = GoogleUrl($"q={Uri.EscapeDataString(string.Join(" ", terms))}&maxResults=10");
                var json = JObject.Parse(await _http.GetStringAsync(url));

                return (json["items"] as JArray ?? new JArray())
                    .Select(item => ParseGoogleVolume(item["volumeInfo"]!))
                    .Where(b => !string.IsNullOrEmpty(b.Title))
                    .ToList();
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Google Books por texto (título \"{title}\", autor \"{author}\")", ex);
                return new List<Book>();
            }
        }

        private async Task<List<Book>> SearchOpenLibraryByTextAsync(string title, string author)
        {
            try
            {
                var query = new List<string>();
                if (title.Length > 0) query.Add($"title={Uri.EscapeDataString(title)}");
                if (author.Length > 0) query.Add($"author={Uri.EscapeDataString(author)}");

                var url = $"https://openlibrary.org/search.json?{string.Join("&", query)}&limit=10&fields={OpenLibrarySearchFields}";
                var json = JObject.Parse(await _http.GetStringAsync(url));

                return (json["docs"] as JArray ?? new JArray())
                    .Select(ParseOpenLibraryDoc)
                    .Where(b => !string.IsNullOrEmpty(b.Title))
                    .ToList();
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Open Library por texto (título \"{title}\", autor \"{author}\")", ex);
                return new List<Book>();
            }
        }

        // search.json solo devuelve por defecto unos pocos campos: hay que pedir el resto
        private const string OpenLibrarySearchFields =
            "title,author_name,publisher,first_publish_year,number_of_pages_median,language,cover_i";

        // Común a la búsqueda por ISBN (search.json?isbn=) y a la búsqueda por título/autor.
        // Ojo: cada resultado es una OBRA, no una edición concreta: "language" y "publisher" traen
        // los de todas sus ediciones y traducciones (Rayuela: 28 idiomas, empezando por ucraniano).
        // Solo se usan cuando hay un único valor, y el ISBN no se toma de aquí porque sería el de
        // una edición cualquiera.
        internal static Book ParseOpenLibraryDoc(JToken doc)
        {
            var book = new Book { Title = doc["title"]?.ToString() ?? string.Empty };

            var authors = doc["author_name"] as JArray;
            if (authors != null)
                book.Author = string.Join(", ", authors.Select(a => a.ToString()));

            if (doc["publisher"] is JArray { Count: 1 } publishers)
                book.Publisher = publishers[0].ToString();

            book.Year = doc["first_publish_year"]?.Value<int?>();
            book.Pages = doc["number_of_pages_median"]?.Value<int?>();

            if (doc["language"] is JArray { Count: 1 } languages)
                book.Language = LanguageName(languages[0].ToString());

            // Portada vía cover_i (cover ID de Open Library)
            var coverId = doc["cover_i"]?.Value<long?>();
            if (coverId.HasValue)
                book.CoverUrl = $"https://covers.openlibrary.org/b/id/{coverId}-L.jpg";

            return book;
        }

        // Google usa códigos ISO 639-1 ("es") y Open Library MARC/ISO 639-2 ("spa"): se traducen
        // al nombre en español para que el filtro por idioma no mezcle "es" con "spa". Los códigos
        // no reconocidos se guardan tal cual, en mayúsculas.
        internal static string LanguageName(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return string.Empty;

            return code.Trim().ToLowerInvariant() switch
            {
                "es" or "spa" => "Español",
                "en" or "eng" => "Inglés",
                "fr" or "fre" or "fra" => "Francés",
                "de" or "ger" or "deu" => "Alemán",
                "it" or "ita" => "Italiano",
                "pt" or "por" => "Portugués",
                "ca" or "cat" => "Catalán",
                "gl" or "glg" => "Gallego",
                "eu" or "baq" or "eus" => "Euskera",
                "ja" or "jpn" => "Japonés",
                _ => code.Trim().ToUpperInvariant()
            };
        }

        // ── API 3: Open Library Search API (endpoint diferente) ───────────────

        private async Task<Book?> SearchOpenLibrarySearchAsync(string isbn)
        {
            try
            {
                var url = $"https://openlibrary.org/search.json?isbn={isbn}&limit=1&fields={OpenLibrarySearchFields}";
                var response = await _http.GetStringAsync(url);
                var json = JObject.Parse(response);

                var docs = json["docs"] as JArray;
                if (docs == null || docs.Count == 0) return null;

                var book = ParseOpenLibraryDoc(docs[0]!);
                book.ISBN = isbn;
                return string.IsNullOrEmpty(book.Title) ? null : book;
            }
            catch (Exception ex) { LoggingService.LogError($"Open Library Search (ISBN {isbn})", ex); return null; }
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
            catch (Exception ex) { LoggingService.LogError($"Crossref (ISBN {isbn})", ex); return null; }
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
            catch (Exception ex) { LoggingService.LogError($"Library of Congress (ISBN {isbn})", ex); return null; }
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
                XNamespace dc = "http://purl.org/dc/elements/1.1/";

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
            catch (Exception ex) { LoggingService.LogError($"British Library (ISBN {isbn})", ex); return null; }
        }

        // ── Descarga de portada ───────────────────────────────────────────────

        public async Task<byte[]?> DownloadCoverAsync(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            try { return await _http.GetByteArrayAsync(url); }
            catch (Exception ex) { LoggingService.LogError($"Descargar portada ({url})", ex); return null; }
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
