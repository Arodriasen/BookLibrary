using System.IO;
using System.Windows;
using System.Windows.Input;
using BookLibrary.ViewModels;
using Microsoft.Win32;

namespace BookLibrary.Views
{
    public partial class BookEditDialog : Window
    {
        private BookEditViewModel Vm => (BookEditViewModel)DataContext;

        public BookEditDialog(BookEditViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            vm.CloseDialog = () => DialogResult = vm.Saved;
            vm.PickCandidate = candidates =>
            {
                var picker = new BookCandidatePickerDialog(candidates) { Owner = this };
                return picker.ShowDialog() == true ? picker.SelectedBook : null;
            };
            Loaded += (_, _) => TxtIsbn.Focus();
        }

        private void TxtIsbn_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                Vm.SearchCommand.Execute(null);
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

        private void BtnChangeCover_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                Title = "Seleccionar portada"
            };
            if (dlg.ShowDialog() == true)
            {
                Vm.CoverData = File.ReadAllBytes(dlg.FileName);
            }
        }
    }
}
