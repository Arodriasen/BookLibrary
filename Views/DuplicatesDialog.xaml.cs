using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using BookLibrary.Models;
using BookLibrary.ViewModels;

namespace BookLibrary.Views
{
    public partial class DuplicatesDialog : Window
    {
        private readonly List<DuplicateGroupViewModel> _groups;

        // Libros que el usuario ha decidido quitar (se envían a la papelera al cerrar con éxito)
        public List<Book> BooksToRemove { get; private set; } = new();

        public DuplicatesDialog(List<List<Book>> groups)
        {
            InitializeComponent();

            _groups = groups.Select((g, i) => new DuplicateGroupViewModel(g, i)).ToList();
            GroupsList.ItemsSource = _groups;
            TxtTitle.Text = groups.Count == 1
                ? "1 grupo de posibles duplicados"
                : $"{groups.Count} grupos de posibles duplicados";
        }

        // Pulsar en cualquier parte de la ficha equivale a marcar su "Conservar este"
        private void Candidate_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (((FrameworkElement)sender).Tag is DuplicateCandidateViewModel candidate)
                candidate.IsKeep = true;
        }

        private void BtnApply_Click(object sender, RoutedEventArgs e)
        {
            BooksToRemove = _groups.SelectMany(g => g.BooksToRemove()).ToList();
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
    }
}
