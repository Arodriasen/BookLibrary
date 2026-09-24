using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using BookLibrary.Data;
using BookLibrary.Services;
using BookLibrary.ViewModels;
using BookLibrary.Views;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;

namespace BookLibrary
{
    public partial class App : Application
    {
        public static BookRepository Repository { get; private set; } = null!;
        public static string CurrentDatabasePath { get; private set; } = string.Empty;
        private static BookApiService _apiService = null!;

        private static readonly string ConfigFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BookLibrary");
        private static readonly string ConfigFile = Path.Combine(ConfigFolder, "config.json");

        public App()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LoggingService.LogError("Excepción no controlada (hilo de interfaz)", e.Exception);
            AppDialog.Show(
                $"Ha ocurrido un error inesperado:\n\n{e.Exception.Message}\n\nSe ha guardado el detalle en el registro de errores.",
                "Error inesperado", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
                LoggingService.LogError("Excepción no controlada (AppDomain)", ex);
        }

        private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            LoggingService.LogError("Excepción no observada en tarea en segundo plano", e.Exception);
            e.SetObserved();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                LoggingService.PurgeOldLogs();

                // Antes de elegir biblioteca, para que ese aviso ya salga con el tema guardado
                IsDarkTheme = LoadConfig().DarkTheme;
                ApplyTheme(IsDarkTheme);

                var dbPath = GetOrSelectDatabase();
                if (dbPath == null)
                {
                    Shutdown();
                    return;
                }

                var db = new BookDbContext(dbPath);
                Repository = new BookRepository(db);
                CurrentDatabasePath = dbPath;
                await Repository.PurgeExpiredTrashAsync();

                _apiService = new BookApiService(LoadGoogleBooksApiKey());

                var mainVm = new MainViewModel(Repository, _apiService);
                var mainWindow = new MainWindow(mainVm);
                mainWindow.Show();

                _ = CheckForUpdatesAsync(mainVm);
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Error al iniciar la aplicación", ex);
                AppDialog.Show(
                    $"Error al iniciar la aplicación:\n\n{ex.Message}\n\n{ex.InnerException?.Message}",
                    "Error de inicio", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }

        // Sin bloquear el arranque: si hay una versión más nueva en GitHub, se avisa en la barra de estado
        private static async Task CheckForUpdatesAsync(MainViewModel mainVm)
        {
            var update = await new UpdateCheckService().CheckForUpdateAsync();
            if (update != null)
                mainVm.ShowUpdateAvailable(update);
        }

        private static string? GetOrSelectDatabase()
        {
            var lastDb = LoadConfig().LastDatabasePath;

            if (!string.IsNullOrEmpty(lastDb) && File.Exists(lastDb))
                return lastDb;

            return PromptForDatabase();
        }

        // Cambia de biblioteca sin reiniciar la app: crea un repositorio nuevo apuntando al .db
        // elegido y lo deja como el activo. Quien llame es responsable de refrescar la interfaz.
        public static async Task<bool> SwitchDatabaseInteractiveAsync()
        {
            var path = PromptForDatabase();
            if (path == null) return false;

            var repo = new BookRepository(new BookDbContext(path));
            await repo.PurgeExpiredTrashAsync();

            Repository.Dispose();
            Repository = repo;
            CurrentDatabasePath = path;
            return true;
        }

        // Renombra (o mueve) el archivo .db actual. Hay que soltar el archivo antes de moverlo:
        // Dispose() cierra la conexión, pero Microsoft.Data.Sqlite mantiene un pool de conexiones
        // que puede seguir reteniendo el archivo hasta que se limpia explícitamente.
        public static string? RenameDatabaseFile(string newFileNameOrPath)
        {
            var fileName = newFileNameOrPath.EndsWith(".db", StringComparison.OrdinalIgnoreCase)
                ? newFileNameOrPath
                : newFileNameOrPath + ".db";
            var newPath = Path.IsPathRooted(fileName)
                ? fileName
                : Path.Combine(Path.GetDirectoryName(CurrentDatabasePath)!, fileName);

            if (string.Equals(newPath, CurrentDatabasePath, StringComparison.OrdinalIgnoreCase))
                return null;

            if (File.Exists(newPath))
                throw new IOException("Ya existe un archivo con ese nombre.");

            Repository.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try
            {
                File.Move(CurrentDatabasePath, newPath);
            }
            finally
            {
                // Tanto si se ha movido como si no, la app tiene que seguir con un repositorio abierto
                var path = File.Exists(newPath) ? newPath : CurrentDatabasePath;
                Repository = new BookRepository(new BookDbContext(path));
                CurrentDatabasePath = path;
                SaveLastPath(path);
            }

            return newPath;
        }

        private static string? PromptForDatabase()
        {
            var result = AppDialog.Show(null,
                "¿Quieres abrir una biblioteca que ya tienes (un archivo .db) o crear una nueva?",
                "Elegir biblioteca",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question,
                yesText: "ABRIR EXISTENTE",
                noText: "CREAR NUEVA");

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

        public static AppConfig LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigFile)) return new AppConfig();
                var json = File.ReadAllText(ConfigFile);
                return JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Leer la configuración (config.json)", ex);
                return new AppConfig();
            }
        }

        // Único punto de escritura de config.json: se lee, se cambia un campo y se guarda todo,
        // para que guardar la ruta de la biblioteca no borre la fecha de la última copia (y al revés).
        private static void UpdateConfig(Action<AppConfig> change, string context)
        {
            try
            {
                var config = LoadConfig();
                change(config);
                Directory.CreateDirectory(ConfigFolder);
                File.WriteAllText(ConfigFile, JsonSerializer.Serialize(config));
            }
            catch (Exception ex) { LoggingService.LogError(context, ex); }
        }

        private static void SaveLastPath(string path) =>
            UpdateConfig(c => c.LastDatabasePath = path, "Guardar ruta de la última biblioteca");

        public static void SaveLastBackupDate(DateTime utc) =>
            UpdateConfig(c => c.LastBackupUtc = utc, "Guardar fecha de la última copia de seguridad");

        // La clave de Google Books se guarda cifrada con DPAPI (ligada al usuario de Windows), igual
        // que las claves de API de VideoGameLibrary: config.json nunca la tiene en texto plano.
        public static string LoadGoogleBooksApiKey() => Unprotect(LoadConfig().GoogleBooksApiKey);

        public static void SaveGoogleBooksApiKey(string apiKey)
        {
            apiKey = apiKey.Trim();
            UpdateConfig(c => c.GoogleBooksApiKey = Protect(apiKey), "Guardar la clave de Google Books");
            _apiService?.UpdateGoogleApiKey(apiKey); // se usa desde ya, sin reiniciar
        }

        internal static string Protect(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;
            var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(plainText), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }

        // Si el valor no es un blob DPAPI válido (p. ej. config.json editado a mano con la clave en
        // texto plano), se devuelve tal cual en vez de fallar.
        internal static string Unprotect(string storedValue)
        {
            if (string.IsNullOrEmpty(storedValue)) return string.Empty;
            try
            {
                var decrypted = ProtectedData.Unprotect(Convert.FromBase64String(storedValue), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }
            catch
            {
                return storedValue;
            }
        }

        public static BookEditViewModel GetEditViewModel()
            => new BookEditViewModel(_apiService);

        // Tema claro/oscuro, igual que en VideoGameLibrary: se conserva el color principal y el
        // secundario y solo cambia la base. Todas las ventanas usan DynamicResource, así que se
        // actualizan al momento sin reabrirlas.
        public static bool IsDarkTheme { get; private set; }

        public static void ToggleTheme()
        {
            IsDarkTheme = !IsDarkTheme;
            ApplyTheme(IsDarkTheme);
            UpdateConfig(c => c.DarkTheme = IsDarkTheme, "Guardar preferencia de tema");
        }

        private static void ApplyTheme(bool dark)
        {
            var paletteHelper = new PaletteHelper();
            var currentTheme = paletteHelper.GetTheme();
            var newTheme = Theme.Create(
                dark ? BaseTheme.Dark : BaseTheme.Light,
                currentTheme.PrimaryMid.Color,
                currentTheme.SecondaryMid.Color);
            paletteHelper.SetTheme(newTheme);
        }

        public class AppConfig
        {
            public string LastDatabasePath { get; set; } = string.Empty;
            public DateTime? LastBackupUtc { get; set; }

            // Cifrada: leer con App.LoadGoogleBooksApiKey, nunca directamente
            public string GoogleBooksApiKey { get; set; } = string.Empty;

            public bool DarkTheme { get; set; }
        }
    }
}
