using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace BookLibrary.Views
{
    // Sustituto con el estilo de la app de MessageBox.Show: mismos parámetros y mismo resultado,
    // para poder cambiar uno por otro sin tocar la lógica de cada llamada. Es una ventana propia (no
    // un md:DialogHost como en VideoGameLibrary) para que funcione también antes de que exista la
    // ventana principal (elegir biblioteca al arrancar, errores de inicio) y desde cualquier
    // diálogo sin tener que prepararlo.
    public partial class AppDialog : Window
    {
        private static readonly Brush InfoBrush = new SolidColorBrush(Color.FromRgb(0x21, 0x96, 0xF3));
        private static readonly Brush QuestionBrush = new SolidColorBrush(Color.FromRgb(0x67, 0x3A, 0xB7));
        private static readonly Brush WarningBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xA0, 0x00));
        private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));

        private MessageBoxResult _result = MessageBoxResult.None;

        private AppDialog(string message, string title, MessageBoxButton buttons, MessageBoxImage image,
                          string? yesText, string? noText)
        {
            InitializeComponent();
            Title = title;
            TxtTitle.Text = title;
            TxtMessage.Text = message;

            (SeverityIcon.Kind, SeverityIcon.Foreground) = image switch
            {
                MessageBoxImage.Error => (PackIconKind.CloseCircleOutline, ErrorBrush),
                MessageBoxImage.Warning => (PackIconKind.AlertCircleOutline, WarningBrush),
                MessageBoxImage.Question => (PackIconKind.HelpCircleOutline, QuestionBrush),
                _ => (PackIconKind.InformationOutline, InfoBrush)
            };

            // Una pregunta de aviso ("¿eliminar definitivamente?") no se confirma con Enter por error
            var safeDefault = image == MessageBoxImage.Warning;

            switch (buttons)
            {
                case MessageBoxButton.OK:
                    AddButton("ACEPTAR", MessageBoxResult.OK, primary: true, isDefault: true, isCancel: true);
                    break;
                case MessageBoxButton.OKCancel:
                    AddButton("CANCELAR", MessageBoxResult.Cancel, primary: false, isDefault: safeDefault, isCancel: true);
                    AddButton("ACEPTAR", MessageBoxResult.OK, primary: true, isDefault: !safeDefault, isCancel: false);
                    break;
                case MessageBoxButton.YesNo:
                    AddButton(noText ?? "NO", MessageBoxResult.No, primary: false, isDefault: safeDefault, isCancel: true);
                    AddButton(yesText ?? "SÍ", MessageBoxResult.Yes, primary: true, isDefault: !safeDefault, isCancel: false);
                    break;
                case MessageBoxButton.YesNoCancel:
                    AddButton("CANCELAR", MessageBoxResult.Cancel, primary: false, isDefault: false, isCancel: true);
                    AddButton(noText ?? "NO", MessageBoxResult.No, primary: false, isDefault: false, isCancel: false, outlined: true);
                    AddButton(yesText ?? "SÍ", MessageBoxResult.Yes, primary: true, isDefault: true, isCancel: false);
                    break;
            }
        }

        private void AddButton(string text, MessageBoxResult result, bool primary, bool isDefault, bool isCancel, bool outlined = false)
        {
            var styleKey = primary ? "MaterialDesignRaisedButton"
                : outlined ? "MaterialDesignOutlinedButton"
                : "MaterialDesignFlatButton";

            var button = new Button
            {
                Content = text,
                Style = (Style)FindResource(styleKey),
                Margin = new Thickness(Buttons.Children.Count == 0 ? 0 : 8, 0, 0, 0),
                IsDefault = isDefault,
                IsCancel = isCancel
            };
            ButtonAssist.SetCornerRadius(button, new CornerRadius(4));
            button.Click += (_, _) =>
            {
                _result = result;
                Close();
            };
            Buttons.Children.Add(button);
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

        // ── Misma forma de uso que MessageBox.Show ────────────────────────────────────────

        public static MessageBoxResult Show(string message, string title, MessageBoxButton buttons, MessageBoxImage image) =>
            Show(null, message, title, buttons, image);

        // yesText/noText: textos propios para los botones Sí/No (p. ej. "ABRIR EXISTENTE" / "CREAR NUEVA")
        public static MessageBoxResult Show(Window? owner, string message, string title,
                                            MessageBoxButton buttons = MessageBoxButton.OK,
                                            MessageBoxImage image = MessageBoxImage.Information,
                                            string? yesText = null, string? noText = null)
        {
            var dialog = new AppDialog(message, title, buttons, image, yesText, noText);

            // Sin dueño explícito se usa la ventana activa de la app; si no hay ninguna (arranque),
            // se centra en pantalla
            owner ??= System.Windows.Application.Current?.Windows.OfType<Window>()
                .FirstOrDefault(w => w.IsActive && w is not AppDialog);
            if (owner != null && owner.IsLoaded)
                dialog.Owner = owner;
            else
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            dialog.ShowDialog();

            // Cerrar con Alt+F4 equivale a la opción de cancelar (o a aceptar, si solo hay ACEPTAR)
            if (dialog._result == MessageBoxResult.None)
                return buttons switch
                {
                    MessageBoxButton.OK => MessageBoxResult.OK,
                    MessageBoxButton.YesNo => MessageBoxResult.No,
                    _ => MessageBoxResult.Cancel
                };
            return dialog._result;
        }
    }
}
