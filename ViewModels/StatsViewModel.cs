using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using BookLibrary.Models;
using BookLibrary.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BookLibrary.ViewModels
{
    public class StatsRow
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Total { get; set; }
        public string PercentageText => Total > 0 ? $"{Count * 100 / Total}%" : string.Empty;
    }

    public partial class StatsViewModel : ObservableObject
    {
        // Autores, géneros... puede haber cientos: solo los más frecuentes
        private const int TopCount = 10;

        private readonly BookRepository _repo;

        [ObservableProperty] private int _totalBooks;
        [ObservableProperty] private int _readCount;
        [ObservableProperty] private int _readingCount;
        [ObservableProperty] private int _pendingCount;
        [ObservableProperty] private string _readPercentageText = "—";
        [ObservableProperty] private int _loanedCount;
        [ObservableProperty] private int _pagesRead;
        [ObservableProperty] private int _wishlistCount;

        public ObservableCollection<StatsRow> ReadByYear { get; } = new();
        public ObservableCollection<StatsRow> ByAuthor { get; } = new();
        public ObservableCollection<StatsRow> ByGenre { get; } = new();
        public ObservableCollection<StatsRow> ByLanguage { get; } = new();
        public ObservableCollection<StatsRow> ByTag { get; } = new();
        public ObservableCollection<StatsRow> AddedByYear { get; } = new();

        public StatsViewModel(BookRepository repo)
        {
            _repo = repo;
        }

        public async Task LoadAsync()
        {
            var all = await _repo.GetAllAsync();
            WishlistCount = all.Count(b => b.IsWishlist);

            // Las estadísticas de la biblioteca no mezclan libros que aún no tienes (lista de deseos)
            var books = all.Where(b => !b.IsWishlist).ToList();
            var read = books.Where(b => b.ReadingStatus == ReadingStatus.Leido).ToList();

            TotalBooks = books.Count;
            ReadCount = read.Count;
            ReadingCount = books.Count(b => b.ReadingStatus == ReadingStatus.Leyendo);
            PendingCount = books.Count(b => b.ReadingStatus == ReadingStatus.Pendiente);
            ReadPercentageText = TotalBooks > 0 ? $"{ReadCount * 100 / TotalBooks}%" : "—";
            LoanedCount = books.Count(b => !string.IsNullOrWhiteSpace(b.LoanedTo));
            PagesRead = read.Sum(b => b.Pages ?? 0);

            // Leídos por año (según la fecha en que se terminaron), en orden cronológico
            Fill(ReadByYear, read.Where(b => b.FinishedDate.HasValue)
                .GroupBy(b => b.FinishedDate!.Value.Year)
                .OrderBy(g => g.Key)
                .Select(g => new StatsRow { Label = g.Key.ToString(), Count = g.Count(), Total = ReadCount }));

            Fill(ByAuthor, Top(books, b => TextLists.Split(b.Author))); // "Borges, Bioy Casares" cuenta para los dos
            Fill(ByGenre, Top(books, b => TextLists.Split(b.Genre)));
            Fill(ByLanguage, Top(books, b => new[] { b.Language }));
            Fill(ByTag, Top(books, b => TextLists.Split(b.Tags)));

            Fill(AddedByYear, books
                .GroupBy(b => b.AddedDate.Year)
                .OrderBy(g => g.Key)
                .Select(g => new StatsRow { Label = g.Key.ToString(), Count = g.Count(), Total = TotalBooks }));
        }

        // Recuento por valor (un libro con varios géneros cuenta en cada uno, pero una sola vez aunque
        // lo tenga repetido), sin distinguir mayúsculas y mostrando la forma más habitual de cada valor
        private static IEnumerable<StatsRow> Top(List<Book> books, System.Func<Book, IEnumerable<string>> selector)
        {
            var total = books.Count;
            return books
                .SelectMany(b => selector(b).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(TextLists.Comparer))
                .GroupBy(v => v, TextLists.Comparer)
                .Select(g => new StatsRow { Label = g.GroupBy(v => v).OrderByDescending(s => s.Count()).First().Key, Count = g.Count(), Total = total })
                .OrderByDescending(r => r.Count)
                .ThenBy(r => r.Label)
                .Take(TopCount);
        }

        private static void Fill(ObservableCollection<StatsRow> target, IEnumerable<StatsRow> rows)
        {
            target.Clear();
            foreach (var row in rows)
                target.Add(row);
        }
    }
}
