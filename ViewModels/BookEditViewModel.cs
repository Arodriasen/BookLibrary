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
        [ObservableProperty] private string _coverUrl = string.Empty;
        [ObservableProperty] private byte[]? _coverData;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private bool _isSearching;
        [ObservableProperty] private string _errorMessage = string.Empty;

        public int BookId { get; set; }
        public bool Saved { get; private set; }
        public System.Action? CloseDialog { get; set; }

        public BookEditViewModel(BookApiService api)
        {
            _api = api;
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
            CoverUrl = book.CoverUrl;
            CoverData = book.CoverData;
            Notes = book.Notes;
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
                ErrorMessage = "ISBN no encontrado en las APIs. Rellena manualmente.";
                return;
            }

            Title = book.Title;
            Author = book.Author;
            Publisher = book.Publisher;
            Year = book.Year;
            CoverUrl = book.CoverUrl;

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
                Title = Title,
                Author = Author,
                Publisher = Publisher,
                Year = Year,
                CoverUrl = CoverUrl,
                CoverData = CoverData,
                Notes = Notes
            };
        }
    }
}
