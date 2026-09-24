using System.Text.RegularExpressions;
using MaterialDesignThemes.Wpf;

namespace BookLibrary.Tests
{
    // WPF no comprueba al compilar que el nombre de un icono (Kind="...") exista: un nombre mal
    // escrito solo revienta al dibujar ese control, con un XamlParseException. Pasó con
    // "BookshelfOutline" en la tarjeta de libro, que tumbaba la app en cuanto había un libro que
    // mostrar. Este test revisa todos los XAML del proyecto contra la lista real de iconos.
    public class XamlIconTests
    {
        private static readonly Regex KindAttribute = new("Kind=\"([A-Za-z0-9]+)\"");
        private static readonly Regex KindSetter = new("Property=\"Kind\" Value=\"([A-Za-z0-9]+)\"");

        private static string ProjectDirectory()
        {
            // Desde bin/<config>/<tfm>/ de los tests, se sube hasta la carpeta con BookLibrary.csproj
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "BookLibrary.csproj")))
                dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException("No se encuentra BookLibrary.csproj");
        }

        [Fact]
        public void Todos_los_iconos_de_los_XAML_existen()
        {
            var root = ProjectDirectory();
            var xamlFiles = Directory.GetFiles(root, "*.xaml", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                         && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                .ToList();
            Assert.NotEmpty(xamlFiles);

            var invalid = new List<string>();
            foreach (var file in xamlFiles)
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in KindAttribute.Matches(lines[i]).Concat(KindSetter.Matches(lines[i])))
                    {
                        var kind = m.Groups[1].Value;
                        if (!Enum.TryParse<PackIconKind>(kind, out _))
                            invalid.Add($"{Path.GetFileName(file)}:{i + 1} → {kind}");
                    }
                }
            }

            Assert.True(invalid.Count == 0, "Iconos que no existen en MaterialDesignThemes:\n" + string.Join("\n", invalid));
        }
    }
}
