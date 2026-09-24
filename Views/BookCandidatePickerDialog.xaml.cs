using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using BookLibrary.Models;

namespace BookLibrary.Views
{
    public partial class BookCandidatePickerDialog : Window
    {
        public Book? SelectedBook { get; private set; }

        public BookCandidatePickerDialog(List<Book> candidates)
        {
            InitializeComponent();
            ItemsList.ItemsSource = candidates;
        }

        private void Candidate_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            SelectedBook = (Book)((FrameworkElement)sender).Tag;
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
    }
}
