using BookLibrary.Models;
using BookLibrary.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace BookLibrary.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly BookRepository _repo;
        private readonly BookApiService _api;

        [ObservableProperty] private ObservableCollection<BookViewModel> _books = new();
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private int _totalBooks;
        [ObservableProperty] private bool _isLoading;
        [ObservableProperty] private string _statusMessage = string.Empty;

        public MainViewModel(BookRepository repo, BookApiService api)
        {
            _repo = repo;
            _api = api;
        }

        partial void OnSearchTextChanged(string value) => _ = LoadBooksAsync();

        [RelayCommand]
        public async Task LoadBooksAsync()
        {
            IsLoading = true;
            var list = await _repo.GetAllAsync(SearchText);
            Books = new ObservableCollection<BookViewModel>(list.Select(BookViewModel.FromModel));
            TotalBooks = await _repo.CountAsync();
            IsLoading = false;
        }

        public async Task<(bool success, string message)> AddBookByIsbnAsync(string isbn)
        {
            isbn = isbn.Replace("-", "").Replace(" ", "").Trim();

            if (string.IsNullOrEmpty(isbn))
                return (false, "El ISBN no puede estar vacío.");

            var existing = await _repo.GetByIsbnAsync(isbn);
            if (existing != null)
                return (false, $"El libro con ISBN {isbn} ya existe en la biblioteca.");

            StatusMessage = "Buscando información del libro...";
            IsLoading = true;

            var book = await _api.SearchByIsbnAsync(isbn);

            if (book == null)
            {
                IsLoading = false;
                StatusMessage = string.Empty;
                return (false, "No se encontró información para este ISBN. Puedes añadirlo manualmente.");
            }

            if (!string.IsNullOrEmpty(book.CoverUrl))
            {
                StatusMessage = "Descargando portada...";
                book.CoverData = await _api.DownloadCoverAsync(book.CoverUrl);
            }

            IsLoading = false;
            StatusMessage = string.Empty;
            return (true, "OK");
        }

        public async Task SaveBookAsync(Book book)
        {
            if (book.Id == 0)
                await _repo.AddAsync(book);
            else
                await _repo.UpdateAsync(book);

            await LoadBooksAsync();
        }

        public async Task DeleteBookAsync(BookViewModel bvm)
        {
            await _repo.DeleteAsync(bvm.Id);
            await LoadBooksAsync();
        }
    }
}
