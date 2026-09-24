using System;
using System.Collections.Generic;
using System.Linq;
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
        [ObservableProperty] private DateTime _addedDate;
        [ObservableProperty] private ReadingStatus _readingStatus;
        [ObservableProperty] private DateTime? _finishedDate;
        [ObservableProperty] private int _rating;
        [ObservableProperty] private string _tags = string.Empty;
        [ObservableProperty] private string _genre = string.Empty;
        [ObservableProperty] private int? _pages;
        [ObservableProperty] private string _language = string.Empty;
        [ObservableProperty] private string _location = string.Empty;
        [ObservableProperty] private bool _isWishlist;
        [ObservableProperty] private string _loanedTo = string.Empty;
        [ObservableProperty] private DateTime? _loanedDate;

        public bool IsLoaned => !string.IsNullOrWhiteSpace(LoanedTo);

        // Para la ficha (BookDetailDialog): las filas vacías no se muestran
        public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
        public bool HasTags => TagList.Count > 0;
        public string AddedDateText => AddedDate.ToString("dd/MM/yyyy");

        public string LoanText => LoanedDate.HasValue
            ? $"Prestado a {LoanedTo} · {LoanedDate:dd/MM/yyyy}"
            : $"Prestado a {LoanedTo}";

        partial void OnLoanedToChanged(string value)
        {
            OnPropertyChanged(nameof(IsLoaned));
            OnPropertyChanged(nameof(LoanText));
        }

        partial void OnLoanedDateChanged(DateTime? value) => OnPropertyChanged(nameof(LoanText));

        public string StatusText => ReadingStatusLabels.ToText(ReadingStatus);

        // Solo los libros leídos muestran la fecha en la que se terminaron
        public string StatusDetail => ReadingStatus == ReadingStatus.Leido && FinishedDate.HasValue
            ? $"{StatusText} · {FinishedDate:dd/MM/yyyy}"
            : StatusText;

        public List<string> TagList => MainViewModel.SplitTags(Tags).ToList();

        // La tarjeta tiene un ancho fijo (160px): en vez de cortar una etiqueta a mitad de palabra
        // se calcula cuántas etiquetas completas caben en un presupuesto aproximado de caracteres
        // y el resto se resume en "+N" (el diálogo de edición siempre muestra la lista completa).
        private const int CardTagCharBudget = 20;

        public List<string> CardVisibleTags
        {
            get
            {
                var all = TagList;
                if (all.Count == 0) return all;

                // La primera etiqueta se muestra siempre (recortada con "..." si hiciera falta)
                var visible = new List<string> { all[0] };
                var used = all[0].Length;
                for (int i = 1; i < all.Count; i++)
                {
                    var cost = all[i].Length + 2; // +2 aproxima el separador entre etiquetas
                    if (used + cost > CardTagCharBudget) break;
                    visible.Add(all[i]);
                    used += cost;
                }
                return visible;
            }
        }

        public int CardHiddenTagCount => TagList.Count - CardVisibleTags.Count;
        public bool HasHiddenTags => CardHiddenTagCount > 0;

        partial void OnTagsChanged(string value)
        {
            OnPropertyChanged(nameof(TagList));
            OnPropertyChanged(nameof(CardVisibleTags));
            OnPropertyChanged(nameof(CardHiddenTagCount));
            OnPropertyChanged(nameof(HasHiddenTags));
        }

        partial void OnReadingStatusChanged(ReadingStatus value)
        {
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusDetail));
        }

        partial void OnFinishedDateChanged(DateTime? value) => OnPropertyChanged(nameof(StatusDetail));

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
            Notes = b.Notes,
            AddedDate = b.AddedDate,
            ReadingStatus = b.ReadingStatus,
            FinishedDate = b.FinishedDate,
            Rating = b.Rating,
            Tags = b.Tags,
            Genre = b.Genre,
            Pages = b.Pages,
            Language = b.Language,
            Location = b.Location,
            IsWishlist = b.IsWishlist,
            LoanedTo = b.LoanedTo,
            LoanedDate = b.LoanedDate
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
            Notes = Notes,
            AddedDate = AddedDate,
            ReadingStatus = ReadingStatus,
            FinishedDate = FinishedDate,
            Rating = Rating,
            Tags = Tags,
            Genre = Genre,
            Pages = Pages,
            Language = Language,
            Location = Location,
            IsWishlist = IsWishlist,
            LoanedTo = LoanedTo,
            LoanedDate = LoanedDate
        };
    }
}
