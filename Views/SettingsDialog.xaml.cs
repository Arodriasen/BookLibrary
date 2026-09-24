using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using BookLibrary.Services;
using BookLibrary.ViewModels;
using Microsoft.Win32;

namespace BookLibrary.Views
{
    public partial class SettingsDialog : Window
    {
        // A partir de este número de días sin copia de seguridad, el aviso se muestra en naranja
        private const int BackupWarningDays = 30;

        // Se marca si desde aquí ha cambiado algo de la biblioteca (importar, papelera, duplicados,
        // otra biblioteca abierta...) para que MainWindow se reconecte a App.Repository y recargue
        public bool Changed { get; private set; }

        public SettingsDialog()
        {
            InitializeComponent();
            ShowCurrentDatabase();
            UpdateLastBackupText(App.LoadConfig().LastBackupUtc);
            TxtGoogleKey.Text = App.LoadGoogleBooksApiKey();
        }

        private void Link_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }

        private void ShowGoogleKeyResult(bool ok, string message)
        {
            TxtGoogleKeyResult.Text = message;
            TxtGoogleKeyResult.Foreground = ok
                ? new SolidColorBrush(Color.FromRgb(0x43, 0xA0, 0x47))
                : Brushes.OrangeRed;
            TxtGoogleKeyResult.Visibility = Visibility.Visible;
        }

        private async void BtnTestGoogleKey_Click(object sender, RoutedEventArgs e)
        {
            ShowGoogleKeyResult(true, "Probando...");
            var (ok, message) = await BookApiService.TestGoogleApiKeyAsync(TxtGoogleKey.Text);
            ShowGoogleKeyResult(ok, message);
        }

        private void BtnSaveGoogleKey_Click(object sender, RoutedEventArgs e)
        {
            App.SaveGoogleBooksApiKey(TxtGoogleKey.Text);
            ShowGoogleKeyResult(true, string.IsNullOrWhiteSpace(TxtGoogleKey.Text)
                ? "Clave eliminada: Google Books se usará sin clave."
                : "Clave guardada. Ya se usa en las búsquedas.");
        }

        private void ShowCurrentDatabase()
        {
            TxtDbName.Text = Path.GetFileNameWithoutExtension(App.CurrentDatabasePath);
            TxtDbPath.Text = App.CurrentDatabasePath;
        }

        private void UpdateLastBackupText(DateTime? lastBackupUtc)
        {
            if (lastBackupUtc == null)
            {
                TxtLastBackup.Text = "Todavía no se ha guardado ninguna copia de seguridad.";
                TxtLastBackup.Foreground = Brushes.OrangeRed;
                return;
            }

            var local = lastBackupUtc.Value.ToLocalTime();
            var days = (int)(DateTime.Now.Date - local.Date).TotalDays;
            var when = days switch
            {
                0 => "hoy",
                1 => "hace 1 día",
                _ => $"hace {days} días"
            };

            TxtLastBackup.Text = $"Última copia de seguridad: {when} ({local:dd/MM/yyyy}).";
            TxtLastBackup.Foreground = days > BackupWarningDays
                ? Brushes.OrangeRed
                : (Brush)FindResource("MaterialDesignBodyLight");
        }

        private async void BtnSwitchDatabase_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!await App.SwitchDatabaseInteractiveAsync()) return;
                Changed = true;
                ShowCurrentDatabase();
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Abrir otra biblioteca", ex);
                MessageBox.Show(this, $"No se ha podido abrir esa biblioteca:\n{ex.Message}",
                    "Abrir otra biblioteca", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRenameDbFile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = "Renombrar el archivo de la biblioteca",
                Filter = "Base de datos (*.db)|*.db",
                DefaultExt = ".db",
                FileName = Path.GetFileNameWithoutExtension(App.CurrentDatabasePath),
                InitialDirectory = Path.GetDirectoryName(App.CurrentDatabasePath),
                OverwritePrompt = false // RenameDatabaseFile ya se niega a pisar un archivo existente
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                var newPath = App.RenameDatabaseFile(dlg.FileName);
                Changed = true; // el repositorio se ha vuelto a abrir: MainWindow tiene que reconectarse
                ShowCurrentDatabase();
                if (newPath != null)
                    MessageBox.Show(this, $"Archivo renombrado a:\n{newPath}", "Renombrar archivo",
                        MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Renombrar el archivo .db", ex);
                MessageBox.Show(this, $"No se ha podido renombrar el archivo:\n{ex.Message}",
                    "Renombrar archivo", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnBackup_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = "Guardar copia de seguridad",
                Filter = "Base de datos (*.db)|*.db",
                DefaultExt = ".db",
                FileName = $"{Path.GetFileNameWithoutExtension(App.CurrentDatabasePath)}_copia_{DateTime.Now:yyyyMMdd}.db"
            };
            if (dlg.ShowDialog() != true) return;

            if (string.Equals(Path.GetFullPath(dlg.FileName), Path.GetFullPath(App.CurrentDatabasePath), StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Elige un archivo distinto del de la biblioteca actual.",
                    "Guardar copia de seguridad", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // VACUUM INTO exige que el destino no exista; SaveFileDialog ya ha pedido confirmación
                // para sobrescribirlo, así que aquí solo se aplica.
                if (File.Exists(dlg.FileName)) File.Delete(dlg.FileName);
                await App.Repository.BackupToAsync(dlg.FileName);

                var now = DateTime.UtcNow;
                App.SaveLastBackupDate(now);
                UpdateLastBackupText(now);

                MessageBox.Show(this, $"Copia de seguridad guardada en:\n{dlg.FileName}",
                    "Guardar copia de seguridad", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Guardar copia de seguridad", ex);
                MessageBox.Show(this, $"No se ha podido guardar la copia de seguridad:\n{ex.Message}",
                    "Guardar copia de seguridad", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnVacuum_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var before = new FileInfo(App.CurrentDatabasePath).Length;
                await App.Repository.VacuumAsync();
                var after = new FileInfo(App.CurrentDatabasePath).Length;

                MessageBox.Show(this,
                    $"Biblioteca compactada.\n\nTamaño: {before / 1024:N0} KB → {after / 1024:N0} KB",
                    "Compactar biblioteca", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Compactar la biblioteca (VACUUM)", ex);
                MessageBox.Show(this, $"No se ha podido compactar la biblioteca:\n{ex.Message}",
                    "Compactar biblioteca", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnFindDuplicates_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var groups = DuplicateFinder.FindGroups(await App.Repository.GetAllAsync());
                if (groups.Count == 0)
                {
                    MessageBox.Show(this, "No se han encontrado libros duplicados en tu biblioteca.",
                        "Buscar duplicados", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dlg = new DuplicatesDialog(groups) { Owner = this };
                if (dlg.ShowDialog() != true || dlg.BooksToRemove.Count == 0) return;

                foreach (var book in dlg.BooksToRemove)
                    await App.Repository.DeleteAsync(book.Id);
                Changed = true;

                MessageBox.Show(this,
                    $"{dlg.BooksToRemove.Count} libro(s) enviados a la papelera. Puedes restaurarlos desde ahí si te equivocaste.",
                    "Buscar duplicados", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Buscar duplicados", ex);
                MessageBox.Show(this, $"No se ha podido completar la búsqueda de duplicados:\n{ex.Message}",
                    "Buscar duplicados", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnOpenDbFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Abre el Explorador con el archivo .db ya seleccionado
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{App.CurrentDatabasePath}\"") { UseShellExecute = true });
            }
            catch (System.Exception ex)
            {
                LoggingService.LogError("Abrir la carpeta de la biblioteca", ex);
                MessageBox.Show(this, $"No se ha podido abrir la carpeta:\n{ex.Message}",
                    "Ajustes", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Importar libros",
                Filter = "CSV o Excel (*.csv;*.xlsx)|*.csv;*.xlsx"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                var importer = new ImportService();
                var headers = importer.ReadHeaders(dlg.FileName);
                if (headers.Count == 0)
                {
                    MessageBox.Show(this, "No se ha podido leer ninguna cabecera de columna en el archivo.",
                        "Importar libros", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var mappingDlg = new ImportColumnMappingDialog(headers, ImportService.GuessMapping(headers)) { Owner = this };
                if (mappingDlg.ShowDialog() != true) return;

                var parsed = importer.ParseFile(dlg.FileName, mappingDlg.Mapping);
                if (parsed.Count == 0)
                {
                    MessageBox.Show(this,
                        "No se ha encontrado ninguna fila válida. Revisa que el archivo tenga una fila de cabecera y una columna con el título.",
                        "Importar libros", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Se compara también con la lista de deseos: el ISBN es único en toda la biblioteca
                var existing = await App.Repository.GetAllAsync();
                var previewItems = ImportService.BuildPreview(parsed, existing)
                    .Select(c => new ImportPreviewItem(c.Book, c.Status)).ToList();

                var previewDlg = new ImportPreviewDialog(previewItems) { Owner = this };
                if (previewDlg.ShowDialog() != true) return;

                if (previewDlg.SelectedBooks.Count == 0)
                {
                    MessageBox.Show(this, "No se ha seleccionado ningún libro para importar.",
                        "Importar libros", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var (added, duplicates) = await App.Repository.ImportAsync(previewDlg.SelectedBooks);
                Changed = true;

                var msg = $"Importación completada.\n\nAñadidos: {added}";
                if (duplicates > 0) msg += $"\nOmitidos por ISBN repetido: {duplicates}";
                MessageBox.Show(this, msg, "Importar libros", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // Lo más habitual: el archivo está abierto en Excel y no se puede leer
                LoggingService.LogError("Importar libros desde CSV/Excel", ex);
                MessageBox.Show(this, $"No se ha podido importar el archivo:\n{ex.Message}",
                    "Importar libros", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnTrash_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new TrashDialog { Owner = this };
            dialog.ShowDialog();
            if (dialog.Changed) Changed = true;
        }

        private void BtnLog_Click(object sender, RoutedEventArgs e) => new LogViewerDialog { Owner = this }.ShowDialog();

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
