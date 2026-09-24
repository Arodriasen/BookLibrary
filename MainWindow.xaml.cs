using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BookLibrary.Services;
using BookLibrary.ViewModels;
using BookLibrary.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace BookLibrary
{
    public partial class MainWindow : Window
    {
        private MainViewModel Vm => (MainViewModel)DataContext;

        public MainWindow(MainViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            UpdateWindowTitle();
            UpdateThemeIcon();
            ApplyFabColors();
            Loaded += async (_, _) =>
            {
                await vm.LoadBooksAsync();
                TxtQuickAdd.Focus(); // listo para escanear nada más abrir
            };
        }

        // El fondo de los círculos del botón flotante se lee del color real del tema (el mismo de
        // la barra superior) en vez de una clave de recurso, igual que en VideoGameLibrary, para
        // que coincida exactamente. Cualquier opción nueva del botón flotante necesita su línea aquí.
        private void ApplyFabColors()
        {
            var primaryMid = new MaterialDesignThemes.Wpf.PaletteHelper().GetTheme().PrimaryMid.Color;
            var brush = new System.Windows.Media.SolidColorBrush(primaryMid);

            FabMain.Background = brush;
            FabSettings.Background = brush;
            FabShortcuts.Background = brush;
            FabTrash.Background = brush;
            FabStats.Background = brush;
            FabWishlist.Background = brush;
        }

        private void BtnToggleTheme_Click(object sender, RoutedEventArgs e)
        {
            App.ToggleTheme();
            UpdateThemeIcon();
        }

        // El icono muestra el tema al que se cambia: luna en claro, sol en oscuro
        private void UpdateThemeIcon() =>
            ThemeIcon.Kind = App.IsDarkTheme
                ? MaterialDesignThemes.Wpf.PackIconKind.WeatherSunny
                : MaterialDesignThemes.Wpf.PackIconKind.WeatherNight;

        private void FabToggle_Click(object sender, MouseButtonEventArgs e) => Vm.IsFabOpen = !Vm.IsFabOpen;

        private void FabOption_Click(object sender, MouseButtonEventArgs e)
        {
            Vm.IsFabOpen = false;

            switch (((FrameworkElement)sender).Tag as string)
            {
                case "wishlist":
                    Vm.ToggleWishlistViewCommand.Execute(null);
                    break;
                case "stats":
                    BtnStats_Click(sender, new RoutedEventArgs());
                    break;
                case "trash":
                    BtnTrash_Click(sender, new RoutedEventArgs());
                    break;
                case "shortcuts":
                    new ShortcutsDialog { Owner = this }.ShowDialog();
                    break;
                case "settings":
                    BtnSettings_Click(sender, new RoutedEventArgs());
                    break;
            }
        }

        // El nombre del archivo .db identifica qué biblioteca está abierta (puede haber varias)
        private void UpdateWindowTitle() =>
            Title = $"Mi Biblioteca — {Path.GetFileNameWithoutExtension(App.CurrentDatabasePath)}";

        // Atajos de teclado. Si se añade o cambia alguno, actualizar también ShortcutsDialog.Shortcuts
        private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var ctrl = Keyboard.Modifiers == ModifierKeys.Control;

            if (e.Key == Key.Escape && TxtSearch.IsKeyboardFocusWithin && Vm.SearchText.Length > 0)
            {
                Vm.SearchText = string.Empty;
                e.Handled = true;
                return;
            }

            switch (e.Key)
            {
                case Key.F1 when Keyboard.Modifiers == ModifierKeys.None:
                    e.Handled = true;
                    new ShortcutsDialog { Owner = this }.ShowDialog();
                    break;
                case Key.F5 when Keyboard.Modifiers == ModifierKeys.None:
                    e.Handled = true;
                    await Vm.LoadBooksAsync();
                    break;
                case Key.F when ctrl:
                    e.Handled = true;
                    TxtSearch.Focus();
                    TxtSearch.SelectAll();
                    break;
                case Key.L when ctrl:
                    e.Handled = true;
                    TxtQuickAdd.Focus();
                    TxtQuickAdd.SelectAll();
                    break;
                case Key.N when ctrl:
                    e.Handled = true;
                    BtnAdd_Click(this, new RoutedEventArgs());
                    break;
                case Key.D when ctrl:
                    e.Handled = true;
                    Vm.ToggleWishlistViewCommand.Execute(null);
                    break;
                case Key.E when ctrl:
                    e.Handled = true;
                    BtnExport_Click(BtnExport, new RoutedEventArgs());
                    break;
                case Key.T when ctrl:
                    e.Handled = true;
                    BtnStats_Click(this, new RoutedEventArgs());
                    break;
                case Key.P when ctrl:
                    e.Handled = true;
                    BtnTrash_Click(this, new RoutedEventArgs());
                    break;
                case Key.OemComma when ctrl:
                    e.Handled = true;
                    BtnSettings_Click(this, new RoutedEventArgs());
                    break;
            }
        }

        private void BtnStats_Click(object sender, RoutedEventArgs e) =>
            new StatsDialog(new StatsViewModel(App.Repository)) { Owner = this }.ShowDialog();


        private void UpdateLink_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Vm.UpdateUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Abrir la página de descarga de la nueva versión", ex);
            }
        }

        private async void TxtQuickAdd_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // Los lectores de código de barras USB escriben el ISBN y mandan Enter al final
            if (e.Key != System.Windows.Input.Key.Enter) return;
            await Vm.QuickAddAsync();
            TxtQuickAdd.Focus();
        }

        private async void BtnMoveToLibrary_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not BookViewModel bvm) return;

            try
            {
                await Vm.MoveToLibraryAsync(bvm);
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Pasar a la biblioteca \"{bvm.Title}\"", ex);
                AppDialog.Show(this, $"No se ha podido pasar el libro a la biblioteca:\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var editVm = App.GetEditViewModel();
            editVm.IsWishlist = Vm.IsWishlistView; // un libro nuevo va a la vista que estás mirando
            var dialog = new BookEditDialog(editVm) { Owner = this };

            if (dialog.ShowDialog() == true)
                await SaveAsync(editVm.ToBook());
        }

        // Ficha de solo lectura (botón del ojo); su botón EDITAR abre el diálogo de edición
        private void BtnView_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not BookViewModel bvm) return;

            var dialog = new BookDetailDialog(bvm) { Owner = this };
            dialog.ShowDialog();

            if (dialog.EditRequested)
                BtnEdit_Click(sender, e);
        }

        private async void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not BookViewModel bvm) return;

            var editVm = App.GetEditViewModel();
            editVm.LoadFromBook(bvm.ToModel());
            var dialog = new BookEditDialog(editVm) { Owner = this };

            if (dialog.ShowDialog() == true)
            {
                var book = editVm.ToBook();
                book.Id = bvm.Id;
                await SaveAsync(book);
            }
        }

        // Guardado común de alta y edición: un ISBN repetido (índice único) es un error esperable
        // del usuario, no un fallo de la app, así que se avisa sin ensuciar el registro de errores.
        private async System.Threading.Tasks.Task SaveAsync(Models.Book book)
        {
            try
            {
                await Vm.SaveBookAsync(book);
            }
            catch (DbUpdateException)
            {
                AppDialog.Show(this, "Ya existe un libro con ese ISBN en la biblioteca.",
                    "ISBN duplicado", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Guardar libro \"{book.Title}\"", ex);
                AppDialog.Show(this, $"No se ha podido guardar el libro:\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not BookViewModel bvm) return;

            var result = AppDialog.Show(this,
                $"¿Enviar \"{bvm.Title}\" a la papelera?\n\nPodrás restaurarlo durante {BookRepository.TrashRetentionDays} días.",
                "Enviar a la papelera",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            try
            {
                await Vm.DeleteBookAsync(bvm);
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Enviar a la papelera \"{bvm.Title}\"", ex);
                AppDialog.Show(this, $"Error al eliminar el libro:\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnTrash_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new TrashDialog { Owner = this };
            dialog.ShowDialog();

            if (dialog.Changed)
                await Vm.LoadBooksAsync(); // por si se ha restaurado algo
        }

        private void BtnLog_Click(object sender, RoutedEventArgs e) => new LogViewerDialog { Owner = this }.ShowDialog();

        private async void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SettingsDialog { Owner = this };
            dialog.ShowDialog();

            if (!dialog.Changed) return;

            // Puede haberse abierto otra biblioteca o renombrado el .db: App.Repository sería otro
            UpdateWindowTitle();
            await Vm.UseRepositoryAsync(App.Repository);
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

            try
            {
                var books = await App.Repository.GetAllAsync();
                var exporter = new ExportService();

                if (format == "xlsx")
                    exporter.ExportToExcel(books, dlg.FileName);
                else
                    exporter.ExportToCsv(books, dlg.FileName);

                AppDialog.Show(this, $"Exportación completada: {dlg.FileName}",
                    "Exportar", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // Lo más habitual: el archivo está abierto en Excel y no se puede sobrescribir
                LoggingService.LogError($"Exportar biblioteca a {format}", ex);
                AppDialog.Show(this, $"No se ha podido exportar:\n{ex.Message}",
                    "Exportar", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
