using BookLibrary.Data;
using BookLibrary.Services;
using BookLibrary.ViewModels;
using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace BookLibrary
{
    public partial class App : Application
    {
        public static BookRepository Repository { get; private set; } = null!;
        private static BookApiService _apiService = null!;

        private static readonly string ConfigFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BookLibrary");
        private static readonly string ConfigFile = Path.Combine(ConfigFolder, "config.json");

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                var dbPath = GetOrSelectDatabase();
                if (dbPath == null)
                {
                    Shutdown();
                    return;
                }

                var db = new BookDbContext(dbPath);
                Repository = new BookRepository(db);
                _apiService = new BookApiService();

                var mainVm = new MainViewModel(Repository, _apiService);
                var mainWindow = new MainWindow(mainVm);
                mainWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al iniciar la aplicación:\n\n{ex.Message}\n\n{ex.InnerException?.Message}",
                    "Error de inicio", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }

        private string? GetOrSelectDatabase()
        {
            var lastDb = LoadLastPath();

            if (!string.IsNullOrEmpty(lastDb) && File.Exists(lastDb))
                return lastDb;

            return PromptForDatabase();
        }

        private string? PromptForDatabase()
        {
            var result = MessageBox.Show(
                "¿Quieres abrir una biblioteca existente o crear una nueva?\n\n" +
                "Sí → Abrir existente (.db)\nNo → Crear nueva",
                "Mi Biblioteca — Seleccionar base de datos",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Cancel) return null;

            if (result == MessageBoxResult.Yes)
            {
                var dlg = new OpenFileDialog
                {
                    Title = "Abrir biblioteca existente",
                    Filter = "Base de datos (*.db)|*.db",
                    DefaultExt = ".db"
                };
                if (dlg.ShowDialog() != true) return null;
                SaveLastPath(dlg.FileName);
                return dlg.FileName;
            }
            else
            {
                var dlg = new SaveFileDialog
                {
                    Title = "Crear nueva biblioteca",
                    Filter = "Base de datos (*.db)|*.db",
                    DefaultExt = ".db",
                    FileName = "MiBiblioteca"
                };
                if (dlg.ShowDialog() != true) return null;
                SaveLastPath(dlg.FileName);
                return dlg.FileName;
            }
        }

        private static string? LoadLastPath()
        {
            try
            {
                if (!File.Exists(ConfigFile)) return null;
                var json = File.ReadAllText(ConfigFile);
                var config = JsonSerializer.Deserialize<AppConfig>(json);
                return config?.LastDatabasePath;
            }
            catch
            {
                return null;
            }
        }

        private static void SaveLastPath(string path)
        {
            try
            {
                Directory.CreateDirectory(ConfigFolder);
                var json = JsonSerializer.Serialize(new AppConfig { LastDatabasePath = path });
                File.WriteAllText(ConfigFile, json);
            }
            catch { }
        }

        public static BookEditViewModel GetEditViewModel()
            => new BookEditViewModel(_apiService);

        private class AppConfig
        {
            public string LastDatabasePath { get; set; } = string.Empty;
        }
    }
}
