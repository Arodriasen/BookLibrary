using System.Windows;
using BookLibrary.ViewModels;

namespace BookLibrary.Views
{
    public partial class BookDetailDialog : Window
    {
        // true si se pulsó EDITAR: MainWindow abre entonces el diálogo de edición del mismo libro
        public bool EditRequested { get; private set; }

        public BookDetailDialog(BookViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            EditRequested = true;
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
