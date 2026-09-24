using BookLibrary.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BookLibrary.ViewModels
{
    public partial class BookViewModel : ObservableObject
    {
        [ObservableProperty] private int _id;
        [ObservableProperty] private string _isbn = string.Empty;
        [ObservableProperty] private string _title = string.Empty;
        [ObservableProperty] private string _author = string.Empty;
        [ObservableProperty] private string _publisher = string.Empty;
        [ObservableProperty] private int? _year;
        [ObservableProperty] private string _coverUrl = string.Empty;
        [ObservableProperty] private byte[]? _coverData;
        [ObservableProperty] private string _notes = string.Empty;

        public static BookViewModel FromModel(Book b) => new()
        {
            Id = b.Id,
            Isbn = b.ISBN ?? string.Empty,
            Title = b.Title,
            Author = b.Author,
            Publisher = b.Publisher,
            Year = b.Year,
            CoverUrl = b.CoverUrl,
            CoverData = b.CoverData,
            Notes = b.Notes
        };

        public Book ToModel() => new()
        {
            Id = Id,
            ISBN = string.IsNullOrEmpty(Isbn) ? null : Isbn,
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
