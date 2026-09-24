using BookLibrary.ViewModels;
using BookLibrary.Views;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace BookLibrary
{
    public partial class MainWindow : Window
    {
        private MainViewModel Vm => (MainViewModel)DataContext;

        public MainWindow(MainViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            Loaded += async (_, _) => await vm.LoadBooksAsync();
        }

        private async void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var editVm = App.GetEditViewModel();
            var dialog = new BookEditDialog(editVm) { Owner = this };

            if (dialog.ShowDialog() == true)
            {
                var book = editVm.ToBook();
                try
                {
                    await Vm.SaveBookAsync(book);
                }
                catch (Microsoft.EntityFrameworkCore.DbUpdateException)
                {
                    MessageBox.Show("Ya existe un libro con ese ISBN en la biblioteca.",
                        "ISBN duplicado", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not ViewModels.BookViewModel bvm) return;

            var editVm = App.GetEditViewModel();
            editVm.LoadFromBook(bvm.ToModel());
            var dialog = new BookEditDialog(editVm) { Owner = this };

            if (dialog.ShowDialog() == true)
            {
                var book = editVm.ToBook();
                book.Id = bvm.Id;
                await Vm.SaveBookAsync(book);
            }
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not ViewModels.BookViewModel bvm) return;

            var result = MessageBox.Show(
                $"¿Eliminar \"{bvm.Title}\" de la biblioteca?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            try
            {
                await Vm.DeleteBookAsync(bvm);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al eliminar el libro:\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu();

            var itemExcel = new MenuItem { Header = "Exportar a Excel (.xlsx)" };
            itemExcel.Click += async (_, _) => await ExportAsync("xlsx");

            var itemCsv = new MenuItem { Header = "Exportar a CSV" };
            itemCsv.Click += async (_, _) => await ExportAsync("csv");

            menu.Items.Add(itemExcel);
            menu.Items.Add(itemCsv);
            menu.PlacementTarget = (Button)sender;
            menu.IsOpen = true;
        }

        private async System.Threading.Tasks.Task ExportAsync(string format)
        {
            var dlg = new SaveFileDialog();

            if (format == "xlsx")
            {
                dlg.Filter = "Excel (*.xlsx)|*.xlsx";
                dlg.FileName = "biblioteca.xlsx";
            }
            else
            {
                dlg.Filter = "CSV (*.csv)|*.csv";
                dlg.FileName = "biblioteca.csv";
            }

            if (dlg.ShowDialog() != true) return;

            var books = await App.Repository.GetAllAsync();
            var exporter = new Services.ExportService();

            if (format == "xlsx")
                exporter.ExportToExcel(books, dlg.FileName);
            else
                exporter.ExportToCsv(books, dlg.FileName);

            MessageBox.Show($"Exportación completada: {dlg.FileName}",
                "Exportar", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
