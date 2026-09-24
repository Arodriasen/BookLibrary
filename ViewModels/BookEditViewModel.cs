using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookLibrary.Models;
using BookLibrary.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BookLibrary.ViewModels
{
    public partial class BookEditViewModel : ObservableObject
    {
        private readonly BookApiService _api;

        [ObservableProperty] private string _dialogTitle = "Añadir libro";
        [ObservableProperty] private string _isbn = string.Empty;
        [ObservableProperty] private string _title = string.Empty;
        [ObservableProperty] private string _author = string.Empty;
        [ObservableProperty] private string _publisher = string.Empty;
        [ObservableProperty] private int? _year;
        [ObservableProperty] private int? _pages;
        [ObservableProperty] private string _genre = string.Empty;
        [ObservableProperty] private string _language = string.Empty;
        [ObservableProperty] private string _location = string.Empty;
        [ObservableProperty] private string _coverUrl = string.Empty;
        [ObservableProperty] private byte[]? _coverData;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private string _tags = string.Empty;
        [ObservableProperty] private int _rating;
        [ObservableProperty] private string _statusText = ReadingStatusLabels.ToText(ReadingStatus.Pendiente);
        [ObservableProperty] private DateTime? _finishedDate;
        [ObservableProperty] private bool _isWishlist;
        [ObservableProperty] private string _loanedTo = string.Empty;
        [ObservableProperty] private DateTime? _loanedDate;
        [ObservableProperty] private bool _isSearching;
        [ObservableProperty] private string _errorMessage = string.Empty;

        // "Elegir otro resultado": tras una búsqueda por título/autor con varios resultados se
        // recuerdan para poder cambiar de edición sin volver a buscar (mismo patrón que
        // VideoGameLibrary). ISBN que puso el último resultado aplicado, para poder sustituirlo.
        [ObservableProperty] private bool _canPickAgain;
        private List<Book>? _lastCandidates;
        private string? _lastAppliedIsbn;

        public IReadOnlyList<string> StatusOptions { get; } =
            ReadingStatusLabels.All.Select(ReadingStatusLabels.ToText).ToList();

        public bool IsFinished => ReadingStatusLabels.FromText(StatusText) == ReadingStatus.Leido;
        public bool IsLoaned => !string.IsNullOrWhiteSpace(LoanedTo);

        public int BookId { get; set; }
        public bool Saved { get; private set; }
        public System.Action? CloseDialog { get; set; }

        // La View resuelve la elección entre varios resultados mostrando un selector; null si el
        // usuario cancela. Sin asignar (p. ej. en tests), se queda con el primer resultado.
        public Func<List<Book>, Book?>? PickCandidate { get; set; }

        public BookEditViewModel(BookApiService api)
        {
            _api = api;
        }

        partial void OnStatusTextChanged(string value)
        {
            OnPropertyChanged(nameof(IsFinished));

            // Al marcarlo como leído se propone la fecha de hoy (editable); si se desmarca, se
            // quita para que un libro pendiente o en curso no conserve una fecha de fin.
            if (IsFinished)
                FinishedDate ??= DateTime.Today;
            else
                FinishedDate = null;
        }

        partial void OnLoanedToChanged(string value)
        {
            OnPropertyChanged(nameof(IsLoaned));

            // Igual que la fecha de fin: al escribir a quién se presta se propone hoy como fecha
            // del préstamo; al vaciar el nombre (lo han devuelto) se quita.
            if (IsLoaned)
                LoanedDate ??= DateTime.Today;
            else
                LoanedDate = null;
        }

        // Pulsar la estrella ya seleccionada la quita (vuelve a "sin puntuar")
        [RelayCommand]
        private void SetRating(string value)
        {
            var parsed = int.Parse(value);
            Rating = Rating == parsed ? 0 : parsed;
        }

        public void LoadFromBook(Book book)
        {
            DialogTitle = "Editar libro";
            BookId = book.Id;
            Isbn = book.ISBN ?? string.Empty;
            Title = book.Title;
            Author = book.Author;
            Publisher = book.Publisher;
            Year = book.Year;
            Pages = book.Pages;
            Genre = book.Genre;
            Language = book.Language;
            Location = book.Location;
            CoverUrl = book.CoverUrl;
            CoverData = book.CoverData;
            Notes = book.Notes;
            Tags = book.Tags;
            Rating = book.Rating;
            StatusText = ReadingStatusLabels.ToText(book.ReadingStatus);
            FinishedDate = book.FinishedDate;
            IsWishlist = book.IsWishlist;
            LoanedTo = book.LoanedTo;
            LoanedDate = book.LoanedDate;
        }

        [RelayCommand]
        public async Task SearchAsync()
        {
            ErrorMessage = string.Empty;
            var isbn = Isbn.Replace("-", "").Replace(" ", "").Trim();
            if (string.IsNullOrEmpty(isbn))
            {
                ErrorMessage = "Introduce un ISBN.";
                return;
            }

            IsSearching = true;
            var book = await _api.SearchByIsbnAsync(isbn);
            IsSearching = false;

            if (book == null)
            {
                ErrorMessage = "ISBN no encontrado. Escribe el título o el autor y pulsa la lupa junto a él, o rellénalo a mano.";
                return;
            }

            await ApplyFoundBookAsync(book);
        }

        // Búsqueda por el título y/o autor ya escritos en el formulario, para libros cuyo ISBN no
        // encuentra ninguna API (ediciones antiguas, locales...) o que no tienen ISBN.
        [RelayCommand]
        public async Task SearchByTextAsync()
        {
            ErrorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Author))
            {
                ErrorMessage = "Escribe el título y/o el autor para buscar.";
                return;
            }

            IsSearching = true;
            var candidates = await _api.SearchByTextAsync(Title, Author);
            IsSearching = false;

            if (candidates.Count == 0)
            {
                ErrorMessage = "No se ha encontrado ningún libro con ese título/autor.";
                CanPickAgain = false;
                return;
            }

            _lastCandidates = candidates;
            CanPickAgain = candidates.Count > 1;

            var chosen = candidates.Count == 1 ? candidates[0]
                : PickCandidate != null ? PickCandidate(candidates)
                : candidates[0];
            if (chosen == null) return; // el usuario canceló el selector

            await ApplyFoundBookAsync(chosen);
        }

        [RelayCommand]
        private async Task PickAgainAsync()
        {
            if (_lastCandidates == null || PickCandidate == null) return;

            var chosen = PickCandidate(_lastCandidates);
            if (chosen != null) await ApplyFoundBookAsync(chosen);
        }

        // Rellena el formulario con lo encontrado. Solo toca los datos bibliográficos: estado,
        // puntuación, etiquetas, préstamo, ubicación y notas son del usuario y no se pisan.
        private async Task ApplyFoundBookAsync(Book book)
        {
            Title = book.Title;
            Author = book.Author;
            Publisher = book.Publisher;
            Year = book.Year;
            CoverUrl = book.CoverUrl;
            if (book.Pages.HasValue) Pages = book.Pages;
            if (!string.IsNullOrEmpty(book.Genre)) Genre = book.Genre;
            if (!string.IsNullOrEmpty(book.Language)) Language = book.Language;
            // El ISBN solo se rellena si estaba vacío o lo había puesto un resultado anterior
            // ("Elegir otro resultado"): uno escrito o escaneado por el usuario no se pisa
            if (!string.IsNullOrEmpty(book.ISBN) && (string.IsNullOrWhiteSpace(Isbn) || Isbn == _lastAppliedIsbn))
            {
                Isbn = book.ISBN;
                _lastAppliedIsbn = book.ISBN;
            }

            if (!string.IsNullOrEmpty(book.CoverUrl))
            {
                IsSearching = true;
                CoverData = await _api.DownloadCoverAsync(book.CoverUrl);
                IsSearching = false;
            }
        }

        [RelayCommand]
        private void Save()
        {
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Title))
            {
                ErrorMessage = "El título es obligatorio.";
                return;
            }

            Saved = true;
            CloseDialog?.Invoke();
        }

        public Book ToBook()
        {
            var cleanIsbn = Isbn.Replace("-", "").Replace(" ", "").Trim();
            return new()
            {
                Id = BookId,
                ISBN = string.IsNullOrEmpty(cleanIsbn) ? null : cleanIsbn,
                Title = Title.Trim(),
                Author = Author.Trim(),
                Publisher = Publisher.Trim(),
                Year = Year,
                Pages = Pages is > 0 ? Pages : null,
                Genre = NormalizeList(Genre),
                Language = Language.Trim(),
                Location = Location.Trim(),
                CoverUrl = CoverUrl,
                CoverData = CoverData,
                Notes = Notes,
                Tags = NormalizeList(Tags),
                Rating = Rating,
                ReadingStatus = ReadingStatusLabels.FromText(StatusText),
                FinishedDate = IsFinished ? FinishedDate : null,
                IsWishlist = IsWishlist,
                LoanedTo = LoanedTo.Trim(),
                LoanedDate = IsLoaned ? LoanedDate : null
            };
        }

        // Etiquetas y géneros: sin espacios sobrantes ni vacíos ni repetidos
        private static string NormalizeList(string value) =>
            string.Join(", ", MainViewModel.SplitTags(value).Distinct(StringComparer.OrdinalIgnoreCase));
    }
}
