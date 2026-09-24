using System.Collections.Generic;
using System.Linq;
using BookLibrary.Models;
using BookLibrary.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BookLibrary.ViewModels
{
    // Un libro dentro de un grupo de posibles duplicados (ver DuplicatesDialog)
    public partial class DuplicateCandidateViewModel : ObservableObject
    {
        public Book Book { get; }
        public string RadioGroup { get; }

        [ObservableProperty] private bool _isKeep;

        public string Title => Book.Title;
        public string Author => Book.Author;
        public byte[]? CoverData => Book.CoverData;
        public string IsbnText => string.IsNullOrEmpty(Book.ISBN) ? "Sin ISBN" : $"ISBN {Book.ISBN}";
        public string AddedText => $"Añadido el {Book.AddedDate:dd/MM/yyyy}";

        public DuplicateCandidateViewModel(Book book, string radioGroup, bool isKeep)
        {
            Book = book;
            RadioGroup = radioGroup;
            _isKeep = isKeep;
        }
    }

    public partial class DuplicateGroupViewModel : ObservableObject
    {
        public List<DuplicateCandidateViewModel> Candidates { get; }
        public string RadioGroup { get; }
        public string Header { get; }

        // "No son duplicados": se conservan todos los libros del grupo
        [ObservableProperty] private bool _keepAll;

        public DuplicateGroupViewModel(List<Book> group, int index)
        {
            RadioGroup = $"duplicados{index}";
            var suggested = DuplicateFinder.SuggestKeep(group);
            Candidates = group.Select(b => new DuplicateCandidateViewModel(b, RadioGroup, b == suggested)).ToList();

            var sameIsbn = group.Select(b => DuplicateFinder.CanonicalIsbn(b.ISBN)).Distinct().Count() == 1
                           && !string.IsNullOrEmpty(group[0].ISBN);
            var where = group[0].IsWishlist ? " · lista de deseos" : string.Empty;
            Header = $"{group.Count} libros con {(sameIsbn ? "el mismo ISBN" : "el mismo título y autor")}{where}";
        }

        // Los que no se conservan (nada si el grupo está marcado como "no son duplicados")
        public IEnumerable<Book> BooksToRemove() =>
            KeepAll ? Enumerable.Empty<Book>() : Candidates.Where(c => !c.IsKeep).Select(c => c.Book);
    }
}
