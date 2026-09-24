using System.Collections.Generic;
using System.Linq;
using System.Windows;
using BookLibrary.Models;
using BookLibrary.Services;
using BookLibrary.ViewModels;

namespace BookLibrary.Views
{
    public partial class ImportPreviewDialog : Window
    {
        private readonly List<ImportPreviewItem> _items;

        public List<Book> SelectedBooks { get; private set; } = new();

        public ImportPreviewDialog(List<ImportPreviewItem> items)
        {
            InitializeComponent();
            _items = items;
            ItemsList.ItemsSource = items;

            var nuevos = items.Count(i => i.Status == ImportItemStatus.Nuevo);
            var yaExiste = items.Count(i => i.Status == ImportItemStatus.YaExiste);
            var duplicados = items.Count(i => i.Status == ImportItemStatus.DuplicadoEnArchivo);
            TxtSummary.Text = $"{items.Count} fila(s) leídas: {nuevos} nuevo(s), {yaExiste} ya en tu biblioteca, {duplicados} duplicado(s) en el archivo.";
        }

        private void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            SelectedBooks = _items.Where(i => i.IsSelected).Select(i => i.Book).ToList();
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
    }
}
