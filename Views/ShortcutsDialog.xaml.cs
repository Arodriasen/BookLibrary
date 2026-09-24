using System.Windows;

namespace BookLibrary.Views
{
    public partial class ShortcutsDialog : Window
    {
        // Misma lista que gestiona MainWindow.Window_PreviewKeyDown: si se añade un atajo allí, añadirlo aquí
        public static readonly (string Keys, string Description)[] Shortcuts =
        {
            ("Ctrl + N", "Añadir un libro"),
            ("Ctrl + L", "Ir a la barra de alta rápida (escanear un ISBN)"),
            ("Ctrl + F", "Buscar en la biblioteca"),
            ("Ctrl + D", "Cambiar entre la biblioteca y la lista de deseos"),
            ("Ctrl + E", "Exportar la biblioteca"),
            ("Ctrl + T", "Estadísticas"),
            ("Ctrl + P", "Papelera"),
            ("Ctrl + ,", "Ajustes"),
            ("F5", "Recargar la biblioteca"),
            ("F1", "Esta lista de atajos"),
            ("Enter", "En la barra de alta rápida: busca el ISBN y añade el libro. En el campo ISBN de un libro: busca sus datos"),
            ("Esc", "En la búsqueda: la borra. En una ventana: la cierra")
        };

        public ShortcutsDialog()
        {
            InitializeComponent();
            ShortcutsList.ItemsSource = System.Array.ConvertAll(Shortcuts, s => new { s.Keys, s.Description });
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
