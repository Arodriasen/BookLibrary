using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using BookLibrary.Models;
using BookLibrary.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;

namespace BookLibrary.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        // No readonly: cambia al abrir otra biblioteca o renombrar el .db (ver UseRepositoryAsync)
        private BookRepository _repo;
        private readonly BookApiService _api;

        public string VersionText { get; } = $"v{UpdateCheckService.GetCurrentVersion().ToString(3)}";

        // Aviso de nueva versión en GitHub (ver App.CheckForUpdatesAsync)
        [ObservableProperty] private bool _isUpdateAvailable;
        [ObservableProperty] private string _updateText = string.Empty;
        public string UpdateUrl { get; private set; } = string.Empty;

        public void ShowUpdateAvailable(UpdateInfo update)
        {
            UpdateUrl = update.Url;
            UpdateText = $"Nueva versión disponible ({update.Version})";
            IsUpdateAvailable = true;
        }

        // Se llama tras abrir otra biblioteca o renombrar el .db desde Ajustes: App ya ha creado
        // el repositorio nuevo y aquí solo se engancha a él. Búsqueda y filtros se limpian porque
        // los de la biblioteca anterior no tienen por qué tener sentido en la nueva.
        public async Task UseRepositoryAsync(BookRepository repo)
        {
            if (!ReferenceEquals(repo, _repo))
            {
                _repo = repo;
                SearchText = string.Empty;
                ClearFilters();
            }
            await LoadBooksAsync();
        }
        private List<Book> _allBooks = new();

        [ObservableProperty] private ObservableCollection<BookViewModel> _books = new();
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private int _totalBooks;
        [ObservableProperty] private bool _isLoading;
        [ObservableProperty] private string _statusMessage = string.Empty;

        [ObservableProperty] private ObservableCollection<FilterOption> _authorFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _publisherFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _yearFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _tagFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _genreFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _languageFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _statusFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _ratingFilters = new();
        [ObservableProperty] private ObservableCollection<FilterOption> _loanFilters = new();
        [ObservableProperty] private bool _hasActiveFilters;
        [ObservableProperty] private string _emptyStateTitle = "Tu biblioteca está vacía";
        [ObservableProperty] private string _emptyStateSubtitle = "Pulsa \"Añadir libro\" o escanea un ISBN para empezar";

        // Vista actual: biblioteca (libros que tienes) o lista de deseos (libros que quieres)
        [ObservableProperty] private bool _isWishlistView;
        [ObservableProperty] private string _viewTitle = "Mi Biblioteca";
        [ObservableProperty] private string _totalSuffixText = "libros";

        // Alta rápida: escanear un ISBN y añadirlo sin abrir el diálogo
        [ObservableProperty] private string _quickAddIsbn = string.Empty;
        [ObservableProperty] private string _quickAddMessage = string.Empty;
        [ObservableProperty] private bool _quickAddIsError;
        [ObservableProperty] private bool _isQuickAdding;

        [ObservableProperty] private string _sortOption = SortByTitle;

        // Cuadrícula de portadas o lista compacta (botón de la barra superior, como en VideoGameLibrary)
        [ObservableProperty] private bool _isListView;

        [RelayCommand]
        private void ToggleListView() => IsListView = !IsListView;

        // Botón flotante (abajo a la derecha, como en VideoGameLibrary): abierto muestra las
        // opciones de lista de deseos, estadísticas, papelera, atajos y ajustes
        [ObservableProperty] private bool _isFabOpen;

        public const string SortByTitle = "Título (A-Z)";
        public const string SortByAuthor = "Autor";
        public const string SortByYear = "Año (más reciente)";
        public const string SortByAdded = "Añadido recientemente";
        public const string SortByRating = "Puntuación";

        private static readonly string[] RatingLabels = { "★★★★★", "★★★★", "★★★", "★★", "★", "Sin puntuar" };
        private static readonly Dictionary<string, int> RatingLabelToValue = new()
        {
            ["★★★★★"] = 5,
            ["★★★★"] = 4,
            ["★★★"] = 3,
            ["★★"] = 2,
            ["★"] = 1,
            ["Sin puntuar"] = 0
        };

        private static readonly string[] StatusLabels =
            ReadingStatusLabels.All.Select(ReadingStatusLabels.ToText).ToArray();

        private const string LoanedLabel = "Prestados";
        private const string AtHomeLabel = "En casa";
        private static readonly string[] LoanLabels = { LoanedLabel, AtHomeLabel };

        public MainViewModel(BookRepository repo, BookApiService api)
        {
            _repo = repo;
            _api = api;
        }

        partial void OnSearchTextChanged(string value) => ApplyFilters();
        partial void OnSortOptionChanged(string value) => ApplyFilters();

        [RelayCommand]
        private void SetSortOption(string option) => SortOption = option;

        [RelayCommand]
        private void ToggleWishlistView()
        {
            IsWishlistView = !IsWishlistView;
            ViewTitle = IsWishlistView ? "Lista de deseos" : "Mi Biblioteca";
            TotalSuffixText = IsWishlistView ? "en la lista de deseos" : "libros";
            QuickAddMessage = string.Empty;

            // Las opciones de filtro salen de los libros de la vista actual
            RebuildFilterOptions();
            ApplyFilters();
        }

        [RelayCommand]
        public async Task LoadBooksAsync()
        {
            IsLoading = true;
            try
            {
                _allBooks = await _repo.GetAllAsync();
                RebuildFilterOptions();
                ApplyFilters();
            }
            finally
            {
                IsLoading = false;
            }
        }

        // Las etiquetas (y los géneros) son texto libre guardado como una única cadena separada
        // por comas (p. ej. "favorito, prestado"). Se separan aquí tanto para construir la faceta
        // de filtros como para comparar, así "favorito" filtra por igual un libro que solo tiene
        // esa etiqueta y uno que tiene varias. internal para poder testearlo desde BookLibrary.Tests.
        internal static string[] SplitTags(string tags) => TextLists.Split(tags);

        private IEnumerable<Book> BooksInCurrentView() => _allBooks.Where(b => b.IsWishlist == IsWishlistView);

        private void RebuildFilterOptions()
        {
            var scoped = BooksInCurrentView().ToList();

            // Autores y géneros separados por comas: "Borges, Bioy Casares" son dos opciones de filtro
            AuthorFilters = RebuildFacet(AuthorFilters, scoped.SelectMany(b => SplitTags(b.Author)));
            PublisherFilters = RebuildFacet(PublisherFilters, scoped.Select(b => b.Publisher));
            YearFilters = RebuildFacet(YearFilters, scoped.Where(b => b.Year.HasValue).Select(b => b.Year!.Value.ToString()));
            TagFilters = RebuildFacet(TagFilters, scoped.SelectMany(b => SplitTags(b.Tags)));
            GenreFilters = RebuildFacet(GenreFilters, scoped.SelectMany(b => SplitTags(b.Genre)));
            LanguageFilters = RebuildFacet(LanguageFilters, scoped.Select(b => b.Language));
            StatusFilters = RebuildFixedFacet(StatusFilters, StatusLabels);
            RatingFilters = RebuildFixedFacet(RatingFilters, RatingLabels);
            LoanFilters = RebuildFixedFacet(LoanFilters, LoanLabels);
        }

        // Faceta derivada de los datos: una opción por cada valor distinto, conservando lo que el
        // usuario ya tenía marcado (p. ej. tras editar un libro y recargar la lista).
        private ObservableCollection<FilterOption> RebuildFacet(ObservableCollection<FilterOption> previous, IEnumerable<string> rawValues)
        {
            // Sin distinguir mayúsculas ("Ficción" y "ficción" son la misma opción), con la forma más habitual
            var previousSelected = previous.Where(f => f.IsSelected).Select(f => f.Value).ToHashSet(TextLists.Comparer);
            var distinct = TextLists.DistinctPreferringMostCommon(rawValues).OrderBy(v => v, TextLists.Comparer);

            var result = new ObservableCollection<FilterOption>();
            foreach (var value in distinct)
                result.Add(new FilterOption { Value = value, IsSelected = previousSelected.Contains(value), OnChanged = ApplyFilters });

            return result;
        }

        // Igual que RebuildFacet, pero para facetas con un conjunto fijo de opciones (Estado,
        // Puntuación, Préstamo): siempre se muestran todas, aunque ningún libro tenga ese valor.
        private ObservableCollection<FilterOption> RebuildFixedFacet(ObservableCollection<FilterOption> previous, string[] labels)
        {
            var previousSelected = previous.Where(f => f.IsSelected).Select(f => f.Value).ToHashSet();

            var result = new ObservableCollection<FilterOption>();
            foreach (var label in labels)
                result.Add(new FilterOption { Value = label, IsSelected = previousSelected.Contains(label), OnChanged = ApplyFilters });

            return result;
        }

        private IEnumerable<ObservableCollection<FilterOption>> AllFacets() => new[]
        {
            AuthorFilters, PublisherFilters, YearFilters, TagFilters, GenreFilters,
            LanguageFilters, StatusFilters, RatingFilters, LoanFilters
        };

        [RelayCommand]
        private void ClearFilters()
        {
            foreach (var facet in AllFacets())
                foreach (var f in facet)
                    f.IsSelected = false;
        }

        private void ApplyFilters()
        {
            IEnumerable<Book> filtered = BooksInCurrentView();

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var s = SearchText.Trim().ToLower();
                filtered = filtered.Where(b =>
                    b.Title.ToLower().Contains(s) ||
                    b.Author.ToLower().Contains(s) ||
                    (b.ISBN != null && b.ISBN.Contains(s)) ||
                    b.Publisher.ToLower().Contains(s) ||
                    b.Tags.ToLower().Contains(s) ||
                    b.Genre.ToLower().Contains(s) ||
                    b.LoanedTo.ToLower().Contains(s));
            }

            var selectedAuthors = Selected(AuthorFilters);
            var selectedPublishers = Selected(PublisherFilters);
            var selectedYears = Selected(YearFilters);
            var selectedTags = Selected(TagFilters);
            var selectedGenres = Selected(GenreFilters);
            var selectedLanguages = Selected(LanguageFilters);
            var selectedStatuses = Selected(StatusFilters).Select(ReadingStatusLabels.FromText).ToHashSet();
            var selectedRatings = Selected(RatingFilters).Select(l => RatingLabelToValue[l]).ToHashSet();
            var selectedLoans = Selected(LoanFilters).Select(l => l == LoanedLabel).ToHashSet();

            if (selectedAuthors.Count > 0)
                filtered = filtered.Where(b => SplitTags(b.Author).Any(selectedAuthors.Contains));
            if (selectedPublishers.Count > 0)
                filtered = filtered.Where(b => selectedPublishers.Contains(b.Publisher.Trim()));
            if (selectedYears.Count > 0)
                filtered = filtered.Where(b => b.Year.HasValue && selectedYears.Contains(b.Year.Value.ToString()));
            if (selectedTags.Count > 0)
                filtered = filtered.Where(b => SplitTags(b.Tags).Any(selectedTags.Contains));
            if (selectedGenres.Count > 0)
                filtered = filtered.Where(b => SplitTags(b.Genre).Any(selectedGenres.Contains));
            if (selectedLanguages.Count > 0)
                filtered = filtered.Where(b => selectedLanguages.Contains(b.Language.Trim()));
            if (selectedStatuses.Count > 0)
                filtered = filtered.Where(b => selectedStatuses.Contains(b.ReadingStatus));
            if (selectedRatings.Count > 0)
                filtered = filtered.Where(b => selectedRatings.Contains(b.Rating));
            if (selectedLoans.Count > 0)
                filtered = filtered.Where(b => selectedLoans.Contains(!string.IsNullOrWhiteSpace(b.LoanedTo)));

            IEnumerable<Book> ordered = SortOption switch
            {
                SortByAuthor => filtered.OrderBy(b => b.Author).ThenBy(b => b.Title),
                SortByYear => filtered.OrderByDescending(b => b.Year ?? 0).ThenBy(b => b.Title),
                SortByAdded => filtered.OrderByDescending(b => b.AddedDate),
                SortByRating => filtered.OrderByDescending(b => b.Rating).ThenBy(b => b.Title),
                _ => filtered.OrderBy(b => b.Title),
            };

            Books = new ObservableCollection<BookViewModel>(ordered.Select(BookViewModel.FromModel));
            TotalBooks = Books.Count;
            HasActiveFilters = AllFacets().Any(facet => facet.Any(f => f.IsSelected));

            // Distingue "no hay ningún libro" de "hay libros, pero ninguno cumple la búsqueda/filtros"
            var viewIsEmpty = !BooksInCurrentView().Any();
            if (!viewIsEmpty)
            {
                EmptyStateTitle = "Ningún libro coincide";
                EmptyStateSubtitle = "Prueba con otra búsqueda o quita algún filtro";
            }
            else if (IsWishlistView)
            {
                EmptyStateTitle = "Tu lista de deseos está vacía";
                EmptyStateSubtitle = "Añade libros que quieras conseguir más adelante";
            }
            else
            {
                EmptyStateTitle = "Tu biblioteca está vacía";
                EmptyStateSubtitle = "Pulsa \"Añadir libro\" o escanea un ISBN para empezar";
            }
        }

        private static HashSet<string> Selected(IEnumerable<FilterOption> facet) =>
            facet.Where(f => f.IsSelected).Select(f => f.Value).ToHashSet(TextLists.Comparer);

        public async Task SaveBookAsync(Book book)
        {
            if (book.Id == 0)
                await _repo.AddAsync(book);
            else
                await _repo.UpdateAsync(book);

            await LoadBooksAsync();
        }

        // Envía el libro a la papelera (se puede restaurar durante BookRepository.TrashRetentionDays)
        public async Task DeleteBookAsync(BookViewModel bvm)
        {
            await _repo.DeleteAsync(bvm.Id);
            await LoadBooksAsync();
        }

        // Ya lo tienes: pasa de la lista de deseos a la biblioteca
        public async Task MoveToLibraryAsync(BookViewModel bvm)
        {
            var book = bvm.ToModel();
            book.IsWishlist = false;
            await _repo.UpdateAsync(book);
            await LoadBooksAsync();
        }

        // Alta rápida: busca el ISBN escaneado y lo guarda directamente (en la vista actual:
        // biblioteca o lista de deseos), sin abrir el diálogo. El resultado se muestra junto a la
        // caja de escaneo para poder seguir escaneando libros seguidos.
        public async Task QuickAddAsync()
        {
            var isbn = BookApiService.NormalizeIsbn(QuickAddIsbn);
            QuickAddIsbn = string.Empty;
            if (isbn.Length == 0 || IsQuickAdding) return;

            IsQuickAdding = true;
            try
            {
                var existing = await FindExistingByIsbnAsync(isbn);
                if (existing != null)
                {
                    var where = existing.IsWishlist ? "en tu lista de deseos" : "en tu biblioteca";
                    ShowQuickAddResult($"\"{existing.Title}\" ya está {where}.", isError: true);
                    return;
                }

                QuickAddMessage = $"Buscando ISBN {isbn}...";
                QuickAddIsError = false;

                var book = await _api.SearchByIsbnAsync(isbn);
                if (book == null)
                {
                    ShowQuickAddResult($"No se ha encontrado el ISBN {isbn}. Usa \"Añadir libro\" para buscarlo por título o rellenarlo a mano.", isError: true);
                    return;
                }

                if (!string.IsNullOrEmpty(book.CoverUrl))
                    book.CoverData = await _api.DownloadCoverAsync(book.CoverUrl);

                book.IsWishlist = IsWishlistView;
                await _repo.AddAsync(book);
                await LoadBooksAsync();
                ShowQuickAddResult($"Añadido: \"{book.Title}\"{(string.IsNullOrEmpty(book.Author) ? "" : $" de {book.Author}")}.", isError: false);
            }
            catch (DbUpdateException)
            {
                ShowQuickAddResult("Ya existe un libro con ese ISBN.", isError: true);
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Alta rápida (ISBN {isbn})", ex);
                ShowQuickAddResult($"No se ha podido añadir el libro: {ex.Message}", isError: true);
            }
            finally
            {
                IsQuickAdding = false;
            }
        }

        // Un mismo libro puede estar guardado con su ISBN-10 o con su ISBN-13: se prueban ambos
        private async Task<Book?> FindExistingByIsbnAsync(string isbn)
        {
            var existing = await _repo.GetByIsbnAsync(isbn);
            if (existing != null) return existing;

            var other = isbn.Length == 13 ? BookApiService.ConvertIsbn13To10(isbn)
                      : isbn.Length == 10 ? BookApiService.ConvertIsbn10To13(isbn)
                      : null;
            return other != null ? await _repo.GetByIsbnAsync(other) : null;
        }

        private void ShowQuickAddResult(string message, bool isError)
        {
            QuickAddMessage = message;
            QuickAddIsError = isError;
        }
    }
}
