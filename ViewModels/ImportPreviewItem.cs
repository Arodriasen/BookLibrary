using System.Windows.Media;
using BookLibrary.Models;
using BookLibrary.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BookLibrary.ViewModels
{
    public partial class ImportPreviewItem : ObservableObject
    {
        public Book Book { get; }
        public ImportItemStatus Status { get; }

        [ObservableProperty] private bool _isSelected;

        public string Title => Book.Title;
        public string Author => Book.Author;
        public int? Year => Book.Year;

        public string StatusText => Status switch
        {
            ImportItemStatus.Nuevo => "Nuevo",
            ImportItemStatus.YaExiste => "Ya está en tu biblioteca",
            ImportItemStatus.DuplicadoEnArchivo => "Duplicado en el archivo",
            _ => string.Empty
        };

        public Brush StatusBrush => Status switch
        {
            ImportItemStatus.Nuevo => Brushes.MediumSeaGreen,
            ImportItemStatus.YaExiste => Brushes.DarkOrange,
            ImportItemStatus.DuplicadoEnArchivo => Brushes.DarkOrange,
            _ => Brushes.Gray
        };

        // Los que ya existen o están repetidos empiezan desmarcados
        public ImportPreviewItem(Book book, ImportItemStatus status)
        {
            Book = book;
            Status = status;
            IsSelected = status == ImportItemStatus.Nuevo;
        }
    }
}
