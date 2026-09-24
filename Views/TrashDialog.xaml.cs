using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using BookLibrary.Models;
using BookLibrary.Services;

namespace BookLibrary.Views
{
    public partial class TrashDialog : Window
    {
        // Se marca cuando algo cambia (restaurar / eliminar) para que MainWindow sepa si debe recargar
        public bool Changed { get; private set; }

        public TrashDialog()
        {
            InitializeComponent();
            Loaded += async (_, _) => await ReloadAsync();
        }

        private async Task ReloadAsync()
        {
            var trash = await App.Repository.GetTrashAsync();
            ItemsList.ItemsSource = trash;
            TxtEmpty.Visibility = trash.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnEmptyTrash.IsEnabled = trash.Count > 0;
        }

        private async void BtnRestore_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not Book book) return;

            try
            {
                await App.Repository.RestoreAsync(book.Id);
                Changed = true;
                await ReloadAsync();
            }
            catch (Exception ex)
            {
                // Lo más probable: mientras estaba en la papelera se añadió otro libro con el mismo ISBN
                LoggingService.LogError($"Restaurar libro de la papelera \"{book.Title}\"", ex);
                MessageBox.Show(this,
                    $"No se ha podido restaurar el libro. Si ya tienes otro con el mismo ISBN en la biblioteca, elimina uno de los dos.\n\n{ex.Message}",
                    "Restaurar", MessageBoxButton.OK, MessageBoxImage.Error);
                await ReloadAsync();
            }
        }

        private async void BtnDeleteForever_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not Book book) return;

            var result = MessageBox.Show(this,
                $"¿Eliminar \"{book.Title}\" definitivamente? Esta acción no se puede deshacer.",
                "Eliminar definitivamente", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                await App.Repository.PermanentlyDeleteAsync(book.Id);
                Changed = true;
                await ReloadAsync();
            }
            catch (Exception ex)
            {
                LoggingService.LogError($"Eliminar definitivamente \"{book.Title}\"", ex);
                MessageBox.Show(this, $"No se ha podido eliminar el libro:\n{ex.Message}",
                    "Eliminar definitivamente", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnEmptyTrash_Click(object sender, RoutedEventArgs e)
        {
            var trash = await App.Repository.GetTrashAsync();
            if (trash.Count == 0) return;

            var result = MessageBox.Show(this,
                $"¿Vaciar la papelera? Se eliminarán definitivamente {trash.Count} libro(s). Esta acción no se puede deshacer.",
                "Vaciar papelera", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                foreach (var book in trash)
                    await App.Repository.PermanentlyDeleteAsync(book.Id);

                Changed = true;
                await ReloadAsync();
            }
            catch (Exception ex)
            {
                LoggingService.LogError("Vaciar papelera", ex);
                MessageBox.Show(this, $"No se ha podido vaciar la papelera:\n{ex.Message}",
                    "Vaciar papelera", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
